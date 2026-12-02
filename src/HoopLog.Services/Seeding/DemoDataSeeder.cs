namespace HoopLog.Services.Seeding
{
    using Data;
    using Data.Models;
    using Data.Models.Enums;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;
    using static SeedChecks;

    // Fills a new database with demo data: a coach, three players, one team, drills of every metric type,
    // and training sessions with drill results. It runs only while the database has no teams, so the data
    // is added once and real data is never touched. Teams, drills, sessions and results are created through
    // the same services the pages use, so the demo data follows the same rules as data entered by users.
    public class DemoDataSeeder
    {
        private const string CoachEmail = "coach@hooplog.local";
        private const string CoachName = "Maria Petrova";
        private const string TeamName = "HoopLog Demo Team";

        // The first player has more sessions than fit on one page of the sessions list.
        private static readonly (string Email, string Name, int Sessions)[] Players =
        {
            ("player1@hooplog.local", "Alex Ivanov", 12),
            ("player2@hooplog.local", "Nikol Georgieva", 4),
            ("player3@hooplog.local", "Daniel Dimitrov", 3)
        };

        private static readonly string?[] Locations = { "School gym", "Outdoor court", null };

        private readonly HoopLogDbContext _db;
        private readonly UserManager<User> _userManager;
        private readonly ITeamService _teamService;
        private readonly IDrillService _drillService;
        private readonly ISessionService _sessionService;
        private readonly SeedOptions _options;
        private readonly ILogger<DemoDataSeeder> _logger;

        public DemoDataSeeder(
            HoopLogDbContext db,
            UserManager<User> userManager,
            ITeamService teamService,
            IDrillService drillService,
            ISessionService sessionService,
            IOptions<SeedOptions> options,
            ILogger<DemoDataSeeder> logger)
        {
            _db = db;
            _userManager = userManager;
            _teamService = teamService;
            _drillService = drillService;
            _sessionService = sessionService;
            _options = options.Value;
            _logger = logger;
        }

        public async Task SeedAsync()
        {
            if (await _db.Teams.AnyAsync())
            {
                _logger.LogInformation("Demo data was not seeded because the database already has teams.");
                return;
            }

            var password = _options.DemoPassword;
            if (string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Seed:DemoPassword is not set, so no demo data was seeded.");
                return;
            }

            // All or nothing: if any part fails, nothing is kept, so the next start can simply try again.
            // The services and UserManager save through this same DbContext, so they join the transaction.
            await using var transaction = await _db.Database.BeginTransactionAsync();

            var coach = await CreateAccountAsync(CoachEmail, CoachName, password);
            var team = await _teamService.CreateAsync(TeamName, coach.Id);

            var drills = NewDrills();
            foreach (var drill in drills)
            {
                EnsureDone(await _drillService.CreateAsync(drill, team.Id, coach.Id), $"create the drill {drill.Name}");
            }

            for (var p = 0; p < Players.Length; p++)
            {
                var (email, name, sessionCount) = Players[p];
                var player = await CreateAccountAsync(email, name, password);
                var joined = await _teamService.JoinAsync(team.JoinCode, player.Id);
                EnsureDone(joined == JoinResult.Joined, $"add {email} to the demo team");

                for (var i = 0; i < sessionCount; i++)
                {
                    var session = NewSession(playerIndex: p, sessionIndex: i);
                    await _sessionService.CreateAsync(session, player.Id);

                    // Two different drills per session; newer sessions (smaller i) have better results.
                    var progress = sessionCount - i;
                    foreach (var drill in new[] { drills[(i + p) % drills.Length], drills[(i + p + 3) % drills.Length] })
                    {
                        var added = await _sessionService.AddDrillResultAsync(NewResult(session, drill, progress), player.Id);
                        EnsureDone(added, $"add a {drill.Name} result for {email}");
                    }
                }
            }

            await transaction.CommitAsync();
            _logger.LogInformation("Seeded demo data: a coach, {PlayerCount} players and the team {TeamName}.", Players.Length, TeamName);
        }

        // Same as registration: the email is also the user name, and every account has the User role.
        private async Task<User> CreateAccountAsync(string email, string displayName, string password)
        {
            var user = new User { UserName = email, Email = email, DisplayName = displayName };
            EnsureSucceeded(await _userManager.CreateAsync(user, password), $"create the demo account {email}");
            EnsureSucceeded(await _userManager.AddToRoleAsync(user, RoleNames.User), $"add {email} to the User role");
            return user;
        }

        // Two drills of each metric type. Durations are recorded in seconds.
        private static Drill[] NewDrills() => new[]
        {
            NewDrill("Free throws", Category.Shooting, DrillMetricType.MakesAttempts, "Ten free throws. Record makes out of attempts."),
            NewDrill("Corner threes", Category.Shooting, DrillMetricType.MakesAttempts, "Ten three-pointers from the corners. Record makes out of attempts."),
            NewDrill("Two-ball dribbling", Category.BallHandling, DrillMetricType.Count, "Dribble two balls at once for one minute. Count the reps."),
            NewDrill("Defensive slides", Category.Defense, DrillMetricType.Count, "Slide from sideline to sideline for one minute. Count the lengths."),
            NewDrill("Sideline sprints", Category.Conditioning, DrillMetricType.Duration, "Sprint to the far sideline and back four times. Record the time."),
            NewDrill("Plank hold", Category.Fitness, DrillMetricType.Duration, "Hold a plank as long as you can. Record the time.")
        };

        private static Drill NewDrill(string name, Category category, DrillMetricType metricType, string description) =>
            new() { Name = name, Category = category, MetricType = metricType, Description = description };

        // Sessions every other day, going back from yesterday; each player trains on different days.
        private static TrainingSession NewSession(int playerIndex, int sessionIndex) => new()
        {
            Date = DateTime.Today.AddDays(-(2 * sessionIndex + 1 + playerIndex)),
            DurationMinutes = 45 + 15 * (sessionIndex % 3),
            Location = Locations[sessionIndex % Locations.Length],
            Notes = sessionIndex == 0 ? "Good session, shots were falling." : null
        };

        // Only the fields of the drill's metric type are set, like the drill result form does.
        private static DrillResult NewResult(TrainingSession session, Drill drill, int progress)
        {
            var result = new DrillResult { SessionId = session.Id, DrillId = drill.Id };
            switch (drill.MetricType)
            {
                case DrillMetricType.MakesAttempts:
                    result.Attempts = 10;
                    result.Makes = 3 + progress % 8;
                    break;
                case DrillMetricType.Count:
                    result.Value = 20 + 2 * progress;
                    break;
                default:
                    result.Value = 30 + 5 * progress;
                    break;
            }

            return result;
        }
    }
}
