namespace HoopLog.Tests.Infrastructure
{
    using HoopLog.Data;
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.Data.Sqlite;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;

    // A fresh SQLite in-memory database for one test.
    // An in-memory SQLite database only exists while its connection is open, so the
    // connection is opened here, shared by every context, and closed in Dispose.
    // Create one per test (for example as a field of the test class, which xUnit
    // creates again for every test), so no test can see another test's data.
    public sealed class TestDatabase : IDisposable
    {
        private readonly SqliteConnection _connection;

        public TestDatabase()
        {
            // Foreign Keys=True makes SQLite enforce relationships and cascade deletes, like SQL Server.
            _connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
            _connection.Open();

            using var db = CreateContext();
            db.Database.EnsureCreated();
        }

        // Every call returns a new context on the same database, so a test can seed, act
        // and check with separate contexts instead of reading entities that are still tracked.
        public HoopLogDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<HoopLogDbContext>()
                .UseSqlite(_connection)
                .Options;

            return new HoopLogDbContext(options);
        }

        // Services for code that works through ASP.NET Core Identity (UserManager, RoleManager)
        // instead of the DbContext. Its stores use contexts from CreateContext, so they work on
        // this same database. Like Program.cs, emails must be unique: only then does Identity
        // also reject a badly formed email. Other options keep Identity's defaults.
        public IServiceCollection CreateIdentityServices()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped(_ => CreateContext());
            services.AddIdentityCore<User>(options => options.User.RequireUniqueEmail = true)
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<HoopLogDbContext>();
            return services;
        }

        // With an email, the user name and normalized fields are filled in the way Identity does it.
        public async Task<User> AddUserAsync(string displayName = "Test User", string? email = null)
        {
            var user = new User { DisplayName = displayName };
            if (email is not null)
            {
                user.Email = user.UserName = email;
                user.NormalizedEmail = user.NormalizedUserName = email.ToUpperInvariant();
            }

            await SaveAsync(user);
            return user;
        }

        // Puts the user in an Identity role, creating the role first if it does not exist yet.
        public async Task AddToRoleAsync(User user, string roleName)
        {
            await using var db = CreateContext();
            var role = await db.Roles.SingleOrDefaultAsync(r => r.Name == roleName);
            if (role is null)
            {
                role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
                db.Roles.Add(role);
            }

            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            await db.SaveChangesAsync();
        }

        public async Task<Team> AddTeamAsync(string name = "Test Team", string? joinCode = null)
        {
            var team = new Team
            {
                Name = name,
                JoinCode = joinCode ?? NewJoinCode(),
                CreatedAt = DateTime.UtcNow
            };
            await SaveAsync(team);
            return team;
        }

        public async Task<TeamMembership> AddMembershipAsync(Team team, User user, TeamRole role)
        {
            var membership = new TeamMembership
            {
                TeamId = team.Id,
                UserId = user.Id,
                Role = role,
                JoinedAt = DateTime.UtcNow
            };
            await SaveAsync(membership);
            return membership;
        }

        public async Task<Drill> AddDrillAsync(
            Team team,
            string name = "Test Drill",
            DrillMetricType metricType = DrillMetricType.MakesAttempts,
            bool isArchived = false,
            string description = "Drill created by a test.")
        {
            var drill = new Drill
            {
                Name = name,
                Category = Category.Shooting,
                Description = description,
                MetricType = metricType,
                TeamId = team.Id,
                IsArchived = isArchived
            };
            await SaveAsync(drill);
            return drill;
        }

        public async Task<TrainingSession> AddSessionAsync(
            User owner,
            DateTime date,
            string? location = null,
            string? notes = null)
        {
            var session = new TrainingSession
            {
                OwnerId = owner.Id,
                Date = date,
                DurationMinutes = 60,
                Location = location,
                Notes = notes
            };
            await SaveAsync(session);
            return session;
        }

        public async Task<DrillResult> AddDrillResultAsync(
            TrainingSession session,
            Drill drill,
            int? makes = 5,
            int? attempts = 10,
            int? value = null)
        {
            var result = new DrillResult
            {
                SessionId = session.Id,
                DrillId = drill.Id,
                Makes = makes,
                Attempts = attempts,
                Value = value
            };
            await SaveAsync(result);
            return result;
        }

        public void Dispose() => _connection.Dispose();

        private async Task SaveAsync(object entity)
        {
            await using var db = CreateContext();
            db.Add(entity);
            await db.SaveChangesAsync();
        }

        // Join codes must be unique; 8 characters of a new GUID are enough for tests.
        private static string NewJoinCode() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
    }
}
