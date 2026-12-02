namespace HoopLog.Tests.Infrastructure
{
    using HoopLog.Data.Models.Enums;
    using Microsoft.EntityFrameworkCore;

    public class TestDatabaseTests : IDisposable
    {
        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        [Fact]
        public async Task Helpers_SaveRowsThatANewContextCanReadBack()
        {
            await using (var empty = _database.CreateContext())
            {
                Assert.False(await empty.Users.AnyAsync());
                Assert.False(await empty.Teams.AnyAsync());
            }

            var coach = await _database.AddUserAsync("Coach");
            var team = await _database.AddTeamAsync("Tigers", "TIGERS01");
            await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            var drill = await _database.AddDrillAsync(team, "Free throws", DrillMetricType.Count);

            await using var db = _database.CreateContext();
            var saved = await db.Drills
                .Include(d => d.Team)
                .ThenInclude(t => t.Memberships)
                .ThenInclude(m => m.User)
                .SingleAsync();

            Assert.Equal(drill.Id, saved.Id);
            Assert.Equal(DrillMetricType.Count, saved.MetricType);
            Assert.Equal("TIGERS01", saved.Team.JoinCode);
            var membership = Assert.Single(saved.Team.Memberships);
            Assert.Equal(TeamRole.Coach, membership.Role);
            Assert.Equal("Coach", membership.User.DisplayName);
        }
    }
}
