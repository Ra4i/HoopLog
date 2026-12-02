namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Models;
    using HoopLog.Tests.Infrastructure;

    public class AdminTeamServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task GetTeamsAsync_ReturnsEveryTeamSortedByNameWithItsOwnMemberCounts()
        {
            var coach = await _database.AddUserAsync("Coach");
            var secondCoach = await _database.AddUserAsync("Second Coach");
            var player = await _database.AddUserAsync("Player");
            var otherPlayer = await _database.AddUserAsync("Other Player");

            var lions = await _database.AddTeamAsync("Lions");
            await _database.AddMembershipAsync(lions, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(lions, player, TeamRole.Player);
            await _database.AddMembershipAsync(lions, otherPlayer, TeamRole.Player);

            // The same people are also in Hawks, with other roles: each team counts only its own memberships.
            var hawks = await _database.AddTeamAsync("Hawks");
            await _database.AddMembershipAsync(hawks, player, TeamRole.Coach);
            await _database.AddMembershipAsync(hawks, secondCoach, TeamRole.Coach);
            await _database.AddMembershipAsync(hawks, coach, TeamRole.Player);

            var bears = await _database.AddTeamAsync("Bears");
            await _database.AddMembershipAsync(bears, secondCoach, TeamRole.Coach);

            var result = await GetTeamsAsync(1);

            Assert.Equal(new[] { bears.Id, hawks.Id, lions.Id }, result.Items.Select(t => t.Id));
            Assert.Equal(new[] { "Bears", "Hawks", "Lions" }, result.Items.Select(t => t.Name));
            Assert.Equal(new[] { 1, 2, 1 }, result.Items.Select(t => t.CoachCount));
            Assert.Equal(new[] { 0, 1, 2 }, result.Items.Select(t => t.PlayerCount));
            Assert.Equal(lions.CreatedAt, result.Items[2].CreatedAt);
            Assert.Equal(1, result.Page);
            Assert.Equal(1, result.TotalPages);
        }

        [Fact]
        public async Task GetTeamsAsync_SameName_KeepsTheOrderTheTeamsWereCreatedIn()
        {
            var first = await _database.AddTeamAsync("Tigers");
            var second = await _database.AddTeamAsync("Tigers");

            var result = await GetTeamsAsync(1);

            Assert.Equal(new[] { first.Id, second.Id }, result.Items.Select(t => t.Id));
        }

        [Fact]
        public async Task GetTeamsAsync_SplitsTeamsIntoPagesOfTen()
        {
            await AddNumberedTeamsAsync(12);

            var first = await GetTeamsAsync(1);
            var second = await GetTeamsAsync(2);

            Assert.Equal(Enumerable.Range(1, 10).Select(i => $"Team {i:00}"), first.Items.Select(t => t.Name));
            Assert.Equal(new[] { "Team 11", "Team 12" }, second.Items.Select(t => t.Name));
            Assert.Equal(2, first.TotalPages);
            Assert.Equal(2, second.TotalPages);
            Assert.Equal(2, second.Page);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-1, 1)]
        [InlineData(2, 2)]
        [InlineData(99, 2)]
        public async Task GetTeamsAsync_PageOutsideTheRange_IsMovedToTheNearestPage(int requested, int expected)
        {
            await AddNumberedTeamsAsync(12);

            var result = await GetTeamsAsync(requested);

            Assert.Equal(expected, result.Page);
            Assert.Equal(expected == 1 ? "Team 01" : "Team 11", result.Items[0].Name);
        }

        [Fact]
        public async Task GetTeamsAsync_NoTeams_ReturnsOneEmptyPage()
        {
            var result = await GetTeamsAsync(1);

            Assert.Empty(result.Items);
            Assert.Equal(1, result.Page);
            Assert.Equal(1, result.TotalPages);
        }

        private async Task<PagedResult<AdminTeamViewModel>> GetTeamsAsync(int page)
        {
            await using var db = _database.CreateContext();
            return await new AdminTeamService(db).GetTeamsAsync(page);
        }

        private async Task AddNumberedTeamsAsync(int count)
        {
            for (var i = 1; i <= count; i++)
            {
                await _database.AddTeamAsync($"Team {i:00}");
            }
        }
    }
}
