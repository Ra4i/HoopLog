namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Models;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;

    public class AdminUserServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task GetUsersAsync_ReturnsEveryUserSortedByNameWithEmailAndAdministratorFlag()
        {
            var zoe = await _database.AddUserAsync("Zoe Kirova", "zoe@club.test");
            await _database.AddToRoleAsync(zoe, RoleNames.User);
            await _database.AddToRoleAsync(zoe, RoleNames.Administrator);
            var anna = await _database.AddUserAsync("Anna Petrova", "anna@hooplog.test");
            await _database.AddToRoleAsync(anna, RoleNames.User);
            var boris = await _database.AddUserAsync("Boris Ivanov", "boris@club.test");

            var result = await GetUsersAsync(new AdminUserQueryModel());

            Assert.Equal(new[] { anna.Id, boris.Id, zoe.Id }, result.Items.Select(u => u.Id));
            Assert.Equal(new[] { "Anna Petrova", "Boris Ivanov", "Zoe Kirova" }, result.Items.Select(u => u.DisplayName));
            Assert.Equal(new[] { "anna@hooplog.test", "boris@club.test", "zoe@club.test" }, result.Items.Select(u => u.Email));
            Assert.Equal(new[] { false, false, true }, result.Items.Select(u => u.IsAdministrator));
            Assert.Equal(1, result.Page);
            Assert.Equal(1, result.TotalPages);
        }

        [Fact]
        public async Task GetUsersAsync_SameName_SortsByEmail()
        {
            await _database.AddUserAsync("Alex", "b@hooplog.test");
            await _database.AddUserAsync("Alex", "a@hooplog.test");

            var result = await GetUsersAsync(new AdminUserQueryModel());

            Assert.Equal(new[] { "a@hooplog.test", "b@hooplog.test" }, result.Items.Select(u => u.Email));
        }

        [Theory]
        [InlineData("anna", "Anna Petrova")]
        [InlineData("IVANOV", "Boris Ivanov")]
        [InlineData("@club.", "Boris Ivanov", "Zoe Kirova")]
        [InlineData("zoe@CLUB.test", "Zoe Kirova")]
        [InlineData("  kirova  ", "Zoe Kirova")]
        [InlineData("nobody")]
        public async Task GetUsersAsync_SearchMatchesPartOfNameOrEmailIgnoringCase(string search, params string[] expectedNames)
        {
            await AddThreeUsersAsync();

            var result = await GetUsersAsync(new AdminUserQueryModel { Search = search });

            Assert.Equal(expectedNames, result.Items.Select(u => u.DisplayName));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task GetUsersAsync_BlankSearch_ReturnsEveryUser(string? search)
        {
            await AddThreeUsersAsync();

            var result = await GetUsersAsync(new AdminUserQueryModel { Search = search });

            Assert.Equal(3, result.Items.Count);
        }

        [Fact]
        public async Task GetUsersAsync_SplitsUsersIntoPagesOfTen()
        {
            await AddNumberedUsersAsync("User", 12);

            var first = await GetUsersAsync(new AdminUserQueryModel { Page = 1 });
            var second = await GetUsersAsync(new AdminUserQueryModel { Page = 2 });

            Assert.Equal(Enumerable.Range(1, 10).Select(i => $"User {i:00}"), first.Items.Select(u => u.DisplayName));
            Assert.Equal(new[] { "User 11", "User 12" }, second.Items.Select(u => u.DisplayName));
            Assert.Equal(2, first.TotalPages);
            Assert.Equal(2, second.TotalPages);
            Assert.Equal(2, second.Page);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-3, 1)]
        [InlineData(2, 2)]
        [InlineData(99, 2)]
        public async Task GetUsersAsync_PageOutsideTheRange_IsMovedToTheNearestPage(int requested, int expected)
        {
            await AddNumberedUsersAsync("User", 12);

            var result = await GetUsersAsync(new AdminUserQueryModel { Page = requested });

            Assert.Equal(expected, result.Page);
            Assert.Equal(expected == 1 ? "User 01" : "User 11", result.Items[0].DisplayName);
        }

        [Fact]
        public async Task GetUsersAsync_PagesCountOnlyTheUsersThatMatchTheSearch()
        {
            await AddNumberedUsersAsync("Player", 12);
            await AddNumberedUsersAsync("Coach", 3);

            var result = await GetUsersAsync(new AdminUserQueryModel { Search = "coach", Page = 2 });

            Assert.Equal(1, result.TotalPages);
            Assert.Equal(1, result.Page);
            Assert.Equal(new[] { "Coach 01", "Coach 02", "Coach 03" }, result.Items.Select(u => u.DisplayName));
        }

        [Fact]
        public async Task GetUsersAsync_NoUsers_ReturnsOneEmptyPage()
        {
            var result = await GetUsersAsync(new AdminUserQueryModel());

            Assert.Empty(result.Items);
            Assert.Equal(1, result.Page);
            Assert.Equal(1, result.TotalPages);
        }

        // PromoteAsync

        [Fact]
        public async Task PromoteAsync_GivesTheAdministratorRoleAndKeepsTheUserRole()
        {
            await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);
            var anna = await AddUserWithRolesAsync("anna", RoleNames.User);

            var result = await CallAsync(s => s.PromoteAsync(anna.Id));

            Assert.Equal(RoleChangeResult.Changed, result);
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(anna));
        }

        [Fact]
        public async Task PromoteAsync_AlreadyAnAdministrator_ChangesNothing()
        {
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);

            var result = await CallAsync(s => s.PromoteAsync(admin.Id));

            Assert.Equal(RoleChangeResult.NoChange, result);
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin));
        }

        [Fact]
        public async Task PromoteAsync_UnknownUser_ReturnsNotFound()
        {
            await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);

            var result = await CallAsync(s => s.PromoteAsync("no-such-user"));

            Assert.Equal(RoleChangeResult.NotFound, result);
        }

        // DemoteAsync

        [Fact]
        public async Task DemoteAsync_RemovesOnlyTheAdministratorRole()
        {
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);
            var boris = await AddUserWithRolesAsync("boris", RoleNames.User, RoleNames.Administrator);

            var result = await CallAsync(s => s.DemoteAsync(boris.Id, admin.Id));

            Assert.Equal(RoleChangeResult.Changed, result);
            Assert.Equal(new[] { "User" }, await RolesOfAsync(boris));
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin));
        }

        [Fact]
        public async Task DemoteAsync_OwnRole_IsRefusedEvenWhenOtherAdministratorsExist()
        {
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);
            await AddUserWithRolesAsync("boris", RoleNames.User, RoleNames.Administrator);

            var result = await CallAsync(s => s.DemoteAsync(admin.Id, admin.Id));

            Assert.Equal(RoleChangeResult.OwnRole, result);
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin));
        }

        [Fact]
        public async Task DemoteAsync_LastAdministrator_IsRefused()
        {
            // The service does not rely on the requester still being an administrator,
            // so it counts the administrators itself before removing the role.
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);
            var anna = await AddUserWithRolesAsync("anna", RoleNames.User);

            var result = await CallAsync(s => s.DemoteAsync(admin.Id, anna.Id));

            Assert.Equal(RoleChangeResult.LastAdministrator, result);
            Assert.Equal(new[] { "Administrator", "User" }, await RolesOfAsync(admin));
        }

        [Fact]
        public async Task DemoteAsync_NotAnAdministrator_ChangesNothing()
        {
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);
            var anna = await AddUserWithRolesAsync("anna", RoleNames.User);

            var result = await CallAsync(s => s.DemoteAsync(anna.Id, admin.Id));

            Assert.Equal(RoleChangeResult.NoChange, result);
            Assert.Equal(new[] { "User" }, await RolesOfAsync(anna));
        }

        [Fact]
        public async Task DemoteAsync_UnknownUser_ReturnsNotFound()
        {
            var admin = await AddUserWithRolesAsync("admin", RoleNames.User, RoleNames.Administrator);

            var result = await CallAsync(s => s.DemoteAsync("no-such-user", admin.Id));

            Assert.Equal(RoleChangeResult.NotFound, result);
        }

        private Task<PagedResult<AdminUserViewModel>> GetUsersAsync(AdminUserQueryModel query) =>
            CallAsync(s => s.GetUsersAsync(query));

        // Runs the service in its own DI scope with Identity, like one web request.
        private async Task<T> CallAsync<T>(Func<AdminUserService, Task<T>> action)
        {
            var services = _database.CreateIdentityServices();
            services.AddScoped<AdminUserService>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<AdminUserService>());
        }

        // The name is also the start of the email, so it must be a valid user name (no spaces):
        // Identity validates the user again whenever a role is added or removed.
        private async Task<User> AddUserWithRolesAsync(string name, params string[] roles)
        {
            var user = await _database.AddUserAsync(name, $"{name}@hooplog.test");
            foreach (var role in roles)
            {
                await _database.AddToRoleAsync(user, role);
            }

            return user;
        }

        private async Task<string[]> RolesOfAsync(User user)
        {
            await using var db = _database.CreateContext();
            return await db.UserRoles
                .Where(ur => ur.UserId == user.Id)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!)
                .OrderBy(name => name)
                .ToArrayAsync();
        }

        private async Task AddThreeUsersAsync()
        {
            await _database.AddUserAsync("Anna Petrova", "anna@hooplog.test");
            await _database.AddUserAsync("Boris Ivanov", "boris@club.test");
            await _database.AddUserAsync("Zoe Kirova", "zoe@club.test");
        }

        private async Task AddNumberedUsersAsync(string name, int count)
        {
            for (var i = 1; i <= count; i++)
            {
                await _database.AddUserAsync($"{name} {i:00}", $"{name.ToLowerInvariant()}{i:00}@hooplog.test");
            }
        }
    }
}
