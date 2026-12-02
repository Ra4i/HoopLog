namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Services;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;

    public class AccountServiceTests : IDisposable
    {
        private const string Email = "player@hooplog.test";
        private const string Password = "Player-Pass-1";

        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task RegisterAsync_CreatesTheAccountWithOnlyTheUserRole()
        {
            await AddRolesAsync();

            var result = await RegisterAsync(Email, Password, "New Player");

            Assert.True(result.Succeeded);
            await using var db = _database.CreateContext();
            var user = await db.Users.SingleAsync();
            Assert.Equal(Email, user.Email);
            Assert.Equal(Email, user.UserName);
            Assert.Equal("New Player", user.DisplayName);
            Assert.True(PasswordMatches(user, Password));
            Assert.Equal(new[] { "User" }, await RolesOfAsync(user.Id));
        }

        [Fact]
        public async Task RegisterAsync_EmailAlreadyTaken_FailsAndAddsNothing()
        {
            await AddRolesAsync();
            Assert.True((await RegisterAsync(Email, Password)).Succeeded);

            var result = await RegisterAsync(Email.ToUpperInvariant(), "Other-Pass-2");

            Assert.False(result.Succeeded);
            Assert.Contains(result.Errors, e => e.Code == "DuplicateEmail");
            await using var db = _database.CreateContext();
            Assert.Equal(1, await db.Users.CountAsync());
            Assert.Equal(1, await db.UserRoles.CountAsync());
        }

        [Fact]
        public async Task RegisterAsync_PasswordRejected_FailsAndAddsNothing()
        {
            await AddRolesAsync();

            var result = await RegisterAsync(Email, "abc");

            Assert.False(result.Succeeded);
            Assert.Contains(result.Errors, e => e.Code == "PasswordTooShort");
            await using var db = _database.CreateContext();
            Assert.False(await db.Users.AnyAsync());
            Assert.False(await db.UserRoles.AnyAsync());
        }

        [Fact]
        public async Task RegisterAsync_UserRoleMissing_ThrowsAndDoesNotKeepTheAccount()
        {
            // No roles, as if startup seeding had not run: Identity throws when it adds the role.
            // The account was already saved inside the transaction, so it must be rolled back.
            await Assert.ThrowsAsync<InvalidOperationException>(() => RegisterAsync(Email, Password));

            await using var db = _database.CreateContext();
            Assert.False(await db.Users.AnyAsync());
        }

        // Runs the service in its own DI scope, like one web request.
        private async Task<IdentityResult> RegisterAsync(string email, string password, string displayName = "Test User")
        {
            var services = _database.CreateIdentityServices();
            services.AddScoped<AccountService>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var user = new User { UserName = email, Email = email, DisplayName = displayName };
            return await scope.ServiceProvider.GetRequiredService<AccountService>().RegisterAsync(user, password);
        }

        // The roles that startup seeding creates.
        private async Task AddRolesAsync()
        {
            await using var db = _database.CreateContext();
            db.Roles.AddRange(
                new IdentityRole("User") { NormalizedName = "USER" },
                new IdentityRole("Administrator") { NormalizedName = "ADMINISTRATOR" });
            await db.SaveChangesAsync();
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
