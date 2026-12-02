namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Services.Seeding;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;

    public class IdentitySeederTests : IDisposable
    {
        private const string AdminEmail = "admin@hooplog.test";
        private const string AdminPassword = "Admin-Pass-123";

        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task SeedAsync_CreatesTheUserAndAdministratorRoles()
        {
            await SeedAsync(adminEmail: null, adminPassword: null);

            await using var db = _database.CreateContext();
            var roles = await db.Roles.OrderBy(r => r.Name).Select(r => r.Name).ToListAsync();
            Assert.Equal(new[] { "Administrator", "User" }, roles);
        }

        [Fact]
        public async Task SeedAsync_CreatesTheAdministratorAccountFromConfiguration()
        {
            await SeedAsync(AdminEmail, AdminPassword);

            await using var db = _database.CreateContext();
            var admin = await db.Users.SingleAsync();
            Assert.Equal(AdminEmail, admin.Email);
            Assert.Equal(AdminEmail, admin.UserName);
            Assert.Equal("Administrator", admin.DisplayName);
            Assert.True(PasswordMatches(admin, AdminPassword));
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin.Id));
        }

        [Fact]
        public async Task SeedAsync_TrimsTheConfiguredEmail()
        {
            await SeedAsync($"  {AdminEmail}  ", AdminPassword);

            await using var db = _database.CreateContext();
            var admin = await db.Users.SingleAsync();
            Assert.Equal(AdminEmail, admin.Email);
            Assert.Equal(AdminEmail, admin.UserName);
        }

        [Fact]
        public async Task SeedAsync_RunTwice_AddsNothingTheSecondTime()
        {
            await SeedAsync(AdminEmail, AdminPassword);
            await SeedAsync(AdminEmail, AdminPassword);

            await using var db = _database.CreateContext();
            Assert.Equal(2, await db.Roles.CountAsync());
            Assert.Equal(1, await db.Users.CountAsync());
            Assert.Equal(2, await db.UserRoles.CountAsync());
        }

        [Fact]
        public async Task SeedAsync_ExistingAccountWithTheEmail_KeepsItsPasswordAndNameAndGetsBothRoles()
        {
            // For example the account from an earlier start, before the password in configuration was changed.
            var existing = await CreateAccountAsync(AdminEmail, "Original-Pass-1", "Original Name");

            await SeedAsync(AdminEmail, AdminPassword);

            await using var db = _database.CreateContext();
            var admin = await db.Users.SingleAsync();
            Assert.Equal(existing.Id, admin.Id);
            Assert.Equal("Original Name", admin.DisplayName);
            Assert.True(PasswordMatches(admin, "Original-Pass-1"));
            Assert.False(PasswordMatches(admin, AdminPassword));
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin.Id));
        }

        [Theory]
        [InlineData(null, AdminPassword)]
        [InlineData("", AdminPassword)]
        [InlineData("   ", AdminPassword)]
        [InlineData(AdminEmail, null)]
        [InlineData(AdminEmail, "")]
        [InlineData(AdminEmail, "   ")]
        public async Task SeedAsync_WithoutAdminEmailOrPassword_CreatesTheRolesButNoAccount(string? email, string? password)
        {
            await SeedAsync(email, password);

            await using var db = _database.CreateContext();
            Assert.Equal(2, await db.Roles.CountAsync());
            Assert.False(await db.Users.AnyAsync());
        }

        [Theory]
        [InlineData(AdminEmail, "abc", "Passwords must be at least")]
        [InlineData("not-an-email", AdminPassword, "Email 'not-an-email' is invalid.")]
        public async Task SeedAsync_ValuesRejectedByIdentity_ThrowWithTheReasonAndCreateNoAccount(
            string email, string password, string reason)
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(email, password));

            Assert.Contains(reason, error.Message);
            Assert.DoesNotContain(password, error.Message);
            await using var db = _database.CreateContext();
            Assert.False(await db.Users.AnyAsync());
        }

        // Runs the seeder the way Program.cs does: in its own DI scope, like one start of the app.
        private async Task SeedAsync(string? adminEmail, string? adminPassword)
        {
            var services = _database.CreateIdentityServices();
            services.Configure<SeedOptions>(options =>
            {
                options.AdminEmail = adminEmail;
                options.AdminPassword = adminPassword;
            });
            services.AddScoped<IdentitySeeder>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }

        private async Task<User> CreateAccountAsync(string email, string password, string displayName)
        {
            await using var provider = _database.CreateIdentityServices().BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var user = new User { UserName = email, Email = email, DisplayName = displayName };
            var result = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(user, password);
            Assert.True(result.Succeeded);
            return user;
        }

        private async Task<string[]> RolesOfAsync(string userId)
        {
            await using var db = _database.CreateContext();
            return await db.UserRoles
                .Where(ur => ur.UserId == userId)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!)
                .OrderBy(name => name)
                .ToArrayAsync();
        }

        private static bool PasswordMatches(User user, string password) =>
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash!, password)
                != PasswordVerificationResult.Failed;
    }
}
