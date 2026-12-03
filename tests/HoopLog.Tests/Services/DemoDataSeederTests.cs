namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Seeding;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;

    public class DemoDataSeederTests : IDisposable
    {
        private const string DemoPassword = "Demo-Pass-123";

        // 8 characters from the join code alphabet (no 0, O, 1 or I).
        private const string JoinCodePattern = "^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{8}$";

        // The demo accounts documented in the README.
        private static readonly Dictionary<string, string> DemoAccounts = new()
        {
            ["coach@hooplog.local"] = "Maria Petrova",
            ["player1@hooplog.local"] = "Alex Ivanov",
            ["player2@hooplog.local"] = "Nikol Georgieva",
            ["player3@hooplog.local"] = "Daniel Dimitrov"
        };

        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task SeedAsync_CreatesTheDemoAccountsWithTheDemoPasswordAndOnlyTheUserRole()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var users = await db.Users.ToListAsync();
            Assert.Equal(DemoAccounts.Keys.Order(), users.Select(u => u.Email!).Order());
            var hasher = new PasswordHasher<User>();
            foreach (var user in users)
            {
                Assert.Equal(user.Email, user.UserName);
                Assert.Equal(DemoAccounts[user.Email!], user.DisplayName);
                Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash!, DemoPassword));
            }

            var roleNames = await db.UserRoles.Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name }).ToListAsync();
            Assert.Equal(users.Select(u => u.Id).Order(), roleNames.Select(x => x.UserId).Order());
            Assert.All(roleNames, x => Assert.Equal("User", x.Name));
        }

        [Fact]
        public async Task SeedAsync_CreatesOneTeamWithTheCoachAndThreePlayers()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var team = await db.Teams.Include(t => t.Memberships).ThenInclude(m => m.User).SingleAsync();
            Assert.Equal("HoopLog Demo Team", team.Name);
            Assert.Matches(JoinCodePattern, team.JoinCode);
            var roles = team.Memberships.ToDictionary(m => m.User.Email!, m => m.Role);
            Assert.Equal(TeamRole.Coach, roles["coach@hooplog.local"]);
            Assert.Equal(TeamRole.Player, roles["player1@hooplog.local"]);
            Assert.Equal(TeamRole.Player, roles["player2@hooplog.local"]);
            Assert.Equal(TeamRole.Player, roles["player3@hooplog.local"]);
            Assert.Equal(4, roles.Count);
        }

        [Fact]
        public async Task SeedAsync_CreatesActiveTeamDrillsOfEveryMetricType()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var team = await db.Teams.SingleAsync();
            var drills = await db.Drills.ToListAsync();
            Assert.All(drills, d => Assert.Equal(team.Id, d.TeamId));
            Assert.All(drills, d => Assert.False(d.IsArchived));
            Assert.Equal(Enum.GetValues<DrillMetricType>(), drills.Select(d => d.MetricType).Distinct().Order());
        }

        [Fact]
        public async Task SeedAsync_GivesTheFirstPlayerMoreSessionsThanFitOnOnePage()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var sessions = await db.TrainingSessions.Where(s => s.Owner.Email == "player1@hooplog.local").CountAsync();
            Assert.True(sessions > SessionService.PageSize, $"{sessions} sessions fit on one page of {SessionService.PageSize}.");
        }

        [Fact]
        public async Task SeedAsync_SessionsFollowTheSessionFormRules()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var sessions = await db.TrainingSessions.ToListAsync();
            Assert.NotEmpty(sessions);
            Assert.All(sessions, s => Assert.InRange(s.Date, new DateTime(2000, 1, 1), DateTime.Today));
            Assert.All(sessions, s => Assert.InRange(s.DurationMinutes, 1, 600));
        }

        [Fact]
        public async Task SeedAsync_DrillResultsFollowTheFormRulesAndCoverEveryDrill()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var results = await db.DrillResults.Include(r => r.Drill).ToListAsync();
            foreach (var result in results)
            {
                if (result.Drill.MetricType == DrillMetricType.MakesAttempts)
                {
                    Assert.NotNull(result.Attempts);
                    Assert.NotNull(result.Makes);
                    Assert.InRange(result.Attempts.Value, 1, 10_000);
                    Assert.InRange(result.Makes.Value, 0, result.Attempts.Value);
                    Assert.Null(result.Value);
                }
                else
                {
                    Assert.NotNull(result.Value);
                    Assert.InRange(result.Value.Value, 0, 100_000);
                    Assert.Null(result.Makes);
                    Assert.Null(result.Attempts);
                }
            }

            var drillIds = await db.Drills.Select(d => d.Id).ToListAsync();
            Assert.Equal(drillIds.Order(), results.Select(r => r.DrillId).Distinct().Order());
        }

        [Fact]
        public async Task SeedAsync_TheCoachSeesEveryResultOnTheProgressPages()
        {
            await SeedAsync();

            await using var db = _database.CreateContext();
            var team = await db.Teams.SingleAsync();
            var coach = await db.Users.SingleAsync(u => u.Email == "coach@hooplog.local");
            var teamService = new TeamService(db);
            var firstPage = await teamService.GetProgressAsync(team.Id, coach.Id, 1);

            Assert.NotNull(firstPage);
            var shown = firstPage.Results.Items.Count;
            for (var page = 2; page <= firstPage.Results.TotalPages; page++)
            {
                var progress = await teamService.GetProgressAsync(team.Id, coach.Id, page);
                shown += progress!.Results.Items.Count;
            }

            Assert.Equal(await db.DrillResults.CountAsync(), shown);
        }

        [Fact]
        public async Task SeedAsync_RunTwice_AddsNothingTheSecondTime()
        {
            await SeedAsync();
            var afterFirstRun = await CountRowsAsync();

            await SeedAsync();

            // Users, user roles, teams, memberships, drills, sessions, drill results.
            Assert.Equal(new[] { 4, 4, 1, 4, 6, 19, 38 }, afterFirstRun);
            Assert.Equal(afterFirstRun, await CountRowsAsync());
        }

        [Fact]
        public async Task SeedAsync_DatabaseAlreadyHasATeam_AddsNothing()
        {
            await _database.AddTeamAsync("Real Team");

            await SeedAsync();

            Assert.Equal(new[] { 0, 0, 1, 0, 0, 0, 0 }, await CountRowsAsync());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task SeedAsync_WithoutDemoPassword_AddsNothing(string? demoPassword)
        {
            await SeedAsync(demoPassword);

            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0 }, await CountRowsAsync());
        }

        [Fact]
        public async Task SeedAsync_DemoPasswordRejectedByIdentity_ThrowsWithTheReasonAndKeepsNothing()
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync("abc"));

            Assert.Contains("Passwords must be at least", error.Message);
            Assert.DoesNotContain("abc", error.Message);
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0 }, await CountRowsAsync());
        }

        [Fact]
        public async Task SeedAsync_FailsPartWay_ThrowsAndKeepsNothing()
        {
            // player2's email is already taken, so seeding fails after the coach, the team, the drills
            // and the first player with all their sessions were saved. The transaction must undo all of it.
            await using (var db = _database.CreateContext())
            {
                db.Users.Add(new User
                {
                    UserName = "player2@hooplog.local",
                    NormalizedUserName = "PLAYER2@HOOPLOG.LOCAL",
                    Email = "player2@hooplog.local",
                    NormalizedEmail = "PLAYER2@HOOPLOG.LOCAL",
                    DisplayName = "Existing User"
                });
                await db.SaveChangesAsync();
            }

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

            Assert.Contains("player2@hooplog.local", error.Message);
            Assert.Equal(new[] { 1, 0, 0, 0, 0, 0, 0 }, await CountRowsAsync());
        }

        // Runs the seeders the way Program.cs does, in one DI scope like one start of the app:
        // first the identity seeder (it creates the roles; no administrator is configured here),
        // then the demo data seeder.
        private async Task SeedAsync(string? demoPassword = DemoPassword)
        {
            var services = _database.CreateIdentityServices();
            services.AddScoped<ITeamService, TeamService>();
            services.AddScoped<IDrillService, DrillService>();
            services.AddScoped<ISessionService, SessionService>();
            services.Configure<SeedOptions>(options => options.DemoPassword = demoPassword);
            services.AddScoped<IdentitySeeder>();
            services.AddScoped<DemoDataSeeder>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
        }

        // Users, user roles, teams, memberships, drills, sessions, drill results.
        private async Task<int[]> CountRowsAsync()
        {
            await using var db = _database.CreateContext();
            return new[]
            {
                await db.Users.CountAsync(),
                await db.UserRoles.CountAsync(),
                await db.Teams.CountAsync(),
                await db.TeamMemberships.CountAsync(),
                await db.Drills.CountAsync(),
                await db.TrainingSessions.CountAsync(),
                await db.DrillResults.CountAsync()
            };
        }
    }
}
