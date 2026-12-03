namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Models;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;

    public class DrillServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        // GetAvailableDrillsAsync (drills a user may log results for)

        [Fact]
        public async Task GetAvailableDrillsAsync_ReturnsActiveDrillsOfAllMyTeams_SortedByNameThenTeam()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var alpha = await AddTeamAsPlayerAsync(me, "Alpha");
            var bravo = await AddCoachedTeamAsync(me, "Bravo");
            var charlie = await AddCoachedTeamAsync(other, "Charlie"); // I am not a member
            await _database.AddDrillAsync(alpha, "Layups");
            await _database.AddDrillAsync(alpha, "Old drill", isArchived: true);
            await _database.AddDrillAsync(bravo, "Layups");
            await _database.AddDrillAsync(bravo, "Free throws");
            await _database.AddDrillAsync(charlie, "Not my team");

            var drills = await CallAsync(s => s.GetAvailableDrillsAsync(me.Id));

            Assert.Equal(
                new[] { "Free throws / Bravo", "Layups / Alpha", "Layups / Bravo" },
                drills.Select(d => $"{d.Name} / {d.Team.Name}"));
        }

        // GetAvailableByIdAsync

        [Fact]
        public async Task GetAvailableByIdAsync_ActiveDrillOfMyTeam_ReturnsIt()
        {
            var me = await _database.AddUserAsync();
            var team = await AddTeamAsPlayerAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups");

            var found = await CallAsync(s => s.GetAvailableByIdAsync(drill.Id, me.Id));

            Assert.NotNull(found);
            Assert.Equal("Layups", found.Name);
        }

        [Fact]
        public async Task GetAvailableByIdAsync_DrillOfATeamIAmNotIn_ReturnsNull()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var othersTeam = await AddCoachedTeamAsync(other);
            var drill = await _database.AddDrillAsync(othersTeam);

            Assert.Null(await CallAsync(s => s.GetAvailableByIdAsync(drill.Id, me.Id)));
        }

        [Fact]
        public async Task GetAvailableByIdAsync_ArchivedDrill_ReturnsNull()
        {
            var me = await _database.AddUserAsync();
            var team = await AddTeamAsPlayerAsync(me);
            var drill = await _database.AddDrillAsync(team, isArchived: true);

            Assert.Null(await CallAsync(s => s.GetAvailableByIdAsync(drill.Id, me.Id)));
        }

        // GetManagedDrillsAsync (drills a coach may edit)

        [Fact]
        public async Task GetManagedDrillsAsync_ReturnsActiveDrillsOfTeamsICoach_SortedByTeamThenName()
        {
            var me = await _database.AddUserAsync();
            var bravo = await AddCoachedTeamAsync(me, "Bravo");
            var alpha = await AddCoachedTeamAsync(me, "Alpha");
            var charlie = await AddTeamAsPlayerAsync(me, "Charlie"); // I only play here
            await _database.AddDrillAsync(bravo, "Ball handling");
            await _database.AddDrillAsync(alpha, "Shooting");
            await _database.AddDrillAsync(alpha, "Defense");
            await _database.AddDrillAsync(alpha, "Old drill", isArchived: true);
            await _database.AddDrillAsync(charlie, "Players only");

            var drills = await GetManagedAsync(me);

            Assert.Equal(
                new[] { "Alpha / Defense", "Alpha / Shooting", "Bravo / Ball handling" },
                drills.Items.Select(d => $"{d.Team.Name} / {d.Name}"));
            Assert.Equal(1, drills.Page);
            Assert.Equal(1, drills.TotalPages);
        }

        [Fact]
        public async Task GetManagedDrillsAsync_TwoTeamsWithTheSameName_KeepsEachTeamsDrillsTogether()
        {
            var me = await _database.AddUserAsync();
            var first = await AddCoachedTeamAsync(me, "Lions");
            var second = await AddCoachedTeamAsync(me, "Lions");
            await _database.AddDrillAsync(first, "B drill");
            await _database.AddDrillAsync(first, "D drill");
            await _database.AddDrillAsync(second, "A drill");
            await _database.AddDrillAsync(second, "C drill");

            var drills = await GetManagedAsync(me);

            Assert.Equal(
                new[] { $"{first.Id} B drill", $"{first.Id} D drill", $"{second.Id} A drill", $"{second.Id} C drill" },
                drills.Items.Select(d => $"{d.TeamId} {d.Name}"));
        }

        [Theory]
        [InlineData("free")]
        [InlineData("FREE")]
        [InlineData("  Free  ")]
        public async Task GetManagedDrillsAsync_Search_MatchesPartOfNameOrDescriptionIgnoringCase(string search)
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            await _database.AddDrillAsync(team, "Free throws", description: "Shots from the line.");
            await _database.AddDrillAsync(team, "Sprints", description: "Run until you are breathing freely.");
            await _database.AddDrillAsync(team, "Defense", description: "Slide your feet.");

            var drills = await GetManagedAsync(me, search);

            Assert.Equal(new[] { "Free throws", "Sprints" }, drills.Items.Select(d => d.Name));
        }

        [Fact]
        public async Task GetManagedDrillsAsync_Search_StillOnlyReturnsActiveDrillsOfTeamsICoach()
        {
            var me = await _database.AddUserAsync();
            var mine = await AddCoachedTeamAsync(me, "Mine");
            var played = await AddTeamAsPlayerAsync(me, "Played");
            var other = await AddCoachedTeamAsync(await _database.AddUserAsync("Stranger"), "Other");
            await _database.AddDrillAsync(mine, "Free throws");
            await _database.AddDrillAsync(mine, "Free throws (old)", isArchived: true);
            await _database.AddDrillAsync(played, "Free throws for players");
            await _database.AddDrillAsync(other, "Free throws elsewhere");

            var drills = await GetManagedAsync(me, "free");

            Assert.Equal(new[] { "Mine / Free throws" }, drills.Items.Select(d => $"{d.Team.Name} / {d.Name}"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task GetManagedDrillsAsync_EmptySearch_ReturnsAllMyDrills(string? search)
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            await _database.AddDrillAsync(team, "Defense");
            await _database.AddDrillAsync(team, "Shooting");

            var drills = await GetManagedAsync(me, search);

            Assert.Equal(new[] { "Defense", "Shooting" }, drills.Items.Select(d => d.Name));
        }

        [Fact]
        public async Task GetManagedDrillsAsync_NothingMatches_ReturnsOneEmptyPage()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            await _database.AddDrillAsync(team, "Defense");

            var drills = await GetManagedAsync(me, "zone press");

            Assert.Empty(drills.Items);
            Assert.Equal(1, drills.Page);
            Assert.Equal(1, drills.TotalPages);
        }

        [Fact]
        public async Task GetManagedDrillsAsync_SplitsDrillsIntoPagesOfTen()
        {
            var me = await _database.AddUserAsync();
            await AddNumberedDrillsAsync(await AddCoachedTeamAsync(me), "Drill", 12);

            var first = await GetManagedAsync(me, page: 1);
            var second = await GetManagedAsync(me, page: 2);

            Assert.Equal(Enumerable.Range(1, 10).Select(i => $"Drill {i:00}"), first.Items.Select(d => d.Name));
            Assert.Equal(new[] { "Drill 11", "Drill 12" }, second.Items.Select(d => d.Name));
            Assert.Equal(2, first.TotalPages);
            Assert.Equal(2, second.TotalPages);
            Assert.Equal(2, second.Page);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-1, 1)]
        [InlineData(2, 2)]
        [InlineData(99, 2)]
        public async Task GetManagedDrillsAsync_PageOutsideTheRange_IsMovedToTheNearestPage(int requested, int expected)
        {
            var me = await _database.AddUserAsync();
            await AddNumberedDrillsAsync(await AddCoachedTeamAsync(me), "Drill", 12);

            var drills = await GetManagedAsync(me, page: requested);

            Assert.Equal(expected, drills.Page);
            Assert.Equal(expected == 1 ? "Drill 01" : "Drill 11", drills.Items[0].Name);
        }

        [Fact]
        public async Task GetManagedDrillsAsync_Search_CountsPagesFromTheMatchingDrillsOnly()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            await AddNumberedDrillsAsync(team, "Shot", 12);
            await AddNumberedDrillsAsync(team, "Run", 3);

            var drills = await GetManagedAsync(me, "run", page: 2);

            Assert.Equal(new[] { "Run 01", "Run 02", "Run 03" }, drills.Items.Select(d => d.Name));
            Assert.Equal(1, drills.Page);
            Assert.Equal(1, drills.TotalPages);
        }

        [Fact]
        public async Task GetManagedDrillsAsync_ManyDrillsWithTheSameName_ShowsEachOnExactlyOnePage()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var ids = new List<int>();
            for (var i = 0; i < 11; i++)
            {
                ids.Add((await _database.AddDrillAsync(team, "Free throws")).Id);
            }

            var first = await GetManagedAsync(me, page: 1);
            var second = await GetManagedAsync(me, page: 2);

            Assert.Equal(ids, first.Items.Concat(second.Items).Select(d => d.Id));
        }

        // GetCoachedTeamsAsync

        [Fact]
        public async Task GetCoachedTeamsAsync_ReturnsOnlyTeamsICoach_SortedByName()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            await AddCoachedTeamAsync(me, "Bravo");
            await AddCoachedTeamAsync(me, "Alpha");
            await AddTeamAsPlayerAsync(me, "Charlie");
            await AddCoachedTeamAsync(other, "Delta");

            var teams = await CallAsync(s => s.GetCoachedTeamsAsync(me.Id));

            Assert.Equal(new[] { "Alpha", "Bravo" }, teams.Select(t => t.Name));
        }

        // GetManagedByIdAsync

        [Fact]
        public async Task GetManagedByIdAsync_CoachOfTeam_ReturnsDrillWithTeam()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me, "Alpha");
            var drill = await _database.AddDrillAsync(team, "Layups");

            var found = await CallAsync(s => s.GetManagedByIdAsync(drill.Id, me.Id));

            Assert.NotNull(found);
            Assert.Equal("Layups", found.Name);
            Assert.Equal("Alpha", found.Team.Name);
        }

        [Fact]
        public async Task GetManagedByIdAsync_PlayerOfTeam_ReturnsNull()
        {
            var me = await _database.AddUserAsync();
            var team = await AddTeamAsPlayerAsync(me);
            var drill = await _database.AddDrillAsync(team);

            Assert.Null(await CallAsync(s => s.GetManagedByIdAsync(drill.Id, me.Id)));
        }

        [Fact]
        public async Task GetManagedByIdAsync_ArchivedDrill_ReturnsNull()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, isArchived: true);

            Assert.Null(await CallAsync(s => s.GetManagedByIdAsync(drill.Id, me.Id)));
        }

        // CreateAsync

        [Fact]
        public async Task CreateAsync_CoachOfTeam_SavesActiveDrillInThatTeam()
        {
            var me = await _database.AddUserAsync();
            var myTeam = await AddCoachedTeamAsync(me);
            var otherTeam = await _database.AddTeamAsync("Other team");
            var drill = new Drill
            {
                Name = "Layups",
                Category = Category.Shooting,
                Description = "Both hands",
                MetricType = DrillMetricType.Count,
                TeamId = otherTeam.Id, // must be replaced by the checked team
                IsArchived = true      // a new drill always starts active
            };

            var created = await CallAsync(s => s.CreateAsync(drill, myTeam.Id, me.Id));

            Assert.True(created);
            await using var db = _database.CreateContext();
            var saved = await db.Drills.SingleAsync();
            Assert.Equal(myTeam.Id, saved.TeamId);
            Assert.False(saved.IsArchived);
            Assert.Equal("Layups", saved.Name);
            Assert.Equal(DrillMetricType.Count, saved.MetricType);
        }

        [Fact]
        public async Task CreateAsync_PlayerOfTeam_ReturnsFalseAndSavesNothing()
        {
            var me = await _database.AddUserAsync();
            await AddCoachedTeamAsync(me, "Team I coach");
            var teamIPlayIn = await AddTeamAsPlayerAsync(me, "Team I play in");

            var created = await CallAsync(s => s.CreateAsync(NewDrill(), teamIPlayIn.Id, me.Id));

            Assert.False(created);
            await AssertDrillCountAsync(0);
        }

        [Fact]
        public async Task CreateAsync_TeamCoachedBySomeoneElse_ReturnsFalseAndSavesNothing()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var othersTeam = await AddCoachedTeamAsync(other);

            var created = await CallAsync(s => s.CreateAsync(NewDrill(), othersTeam.Id, me.Id));

            Assert.False(created);
            await AssertDrillCountAsync(0);
        }

        // UpdateAsync

        [Fact]
        public async Task UpdateAsync_CoachAndNoResults_SavesAllFieldsIncludingMetricType()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups", DrillMetricType.MakesAttempts);

            var outcome = await CallAsync(s => s.UpdateAsync(new Drill
            {
                Id = drill.Id,
                Name = "Plank",
                Category = Category.Fitness,
                Description = "Hold the position",
                MetricType = DrillMetricType.Duration
            }, me.Id));

            Assert.Equal(DrillUpdateResult.Updated, outcome);
            var saved = await ReadDrillAsync(drill.Id);
            Assert.Equal("Plank", saved.Name);
            Assert.Equal(Category.Fitness, saved.Category);
            Assert.Equal("Hold the position", saved.Description);
            Assert.Equal(DrillMetricType.Duration, saved.MetricType);
            Assert.Equal(team.Id, saved.TeamId);
        }

        [Fact]
        public async Task UpdateAsync_ChangingMetricTypeWhenResultsExist_ReturnsMetricTypeLockedAndChangesNothing()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups", DrillMetricType.MakesAttempts);
            await AddResultByPlayerAsync(team, drill);

            var outcome = await CallAsync(s => s.UpdateAsync(new Drill
            {
                Id = drill.Id,
                Name = "Renamed",
                Category = Category.Shooting,
                Description = "Changed",
                MetricType = DrillMetricType.Count
            }, me.Id));

            Assert.Equal(DrillUpdateResult.MetricTypeLocked, outcome);
            var saved = await ReadDrillAsync(drill.Id);
            Assert.Equal("Layups", saved.Name);
            Assert.Equal(DrillMetricType.MakesAttempts, saved.MetricType);
        }

        [Fact]
        public async Task UpdateAsync_SameMetricTypeWhenResultsExist_SavesOtherFields()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups", DrillMetricType.MakesAttempts);
            await AddResultByPlayerAsync(team, drill);

            var outcome = await CallAsync(s => s.UpdateAsync(new Drill
            {
                Id = drill.Id,
                Name = "Reverse layups",
                Category = Category.Shooting,
                Description = "Changed",
                MetricType = DrillMetricType.MakesAttempts
            }, me.Id));

            Assert.Equal(DrillUpdateResult.Updated, outcome);
            Assert.Equal("Reverse layups", (await ReadDrillAsync(drill.Id)).Name);
        }

        [Fact]
        public async Task UpdateAsync_PlayerOfTeam_ReturnsNotFoundAndChangesNothing()
        {
            var me = await _database.AddUserAsync();
            var team = await AddTeamAsPlayerAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups");

            var outcome = await CallAsync(s => s.UpdateAsync(NewDrill(drill.Id, "Renamed"), me.Id));

            Assert.Equal(DrillUpdateResult.NotFound, outcome);
            Assert.Equal("Layups", (await ReadDrillAsync(drill.Id)).Name);
        }

        [Fact]
        public async Task UpdateAsync_ArchivedDrill_ReturnsNotFoundAndChangesNothing()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, "Layups", isArchived: true);

            var outcome = await CallAsync(s => s.UpdateAsync(NewDrill(drill.Id, "Renamed"), me.Id));

            Assert.Equal(DrillUpdateResult.NotFound, outcome);
            Assert.Equal("Layups", (await ReadDrillAsync(drill.Id)).Name);
        }

        // ArchiveAsync

        [Fact]
        public async Task ArchiveAsync_CoachOfTeam_ArchivesDrillAndKeepsItsResults()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team);
            await AddResultByPlayerAsync(team, drill);

            var archived = await CallAsync(s => s.ArchiveAsync(drill.Id, me.Id));

            Assert.True(archived);
            Assert.True((await ReadDrillAsync(drill.Id)).IsArchived);
            await using var db = _database.CreateContext();
            Assert.Equal(1, await db.DrillResults.CountAsync(r => r.DrillId == drill.Id));
        }

        [Fact]
        public async Task ArchiveAsync_PlayerOfTeam_ReturnsFalseAndKeepsDrillActive()
        {
            var me = await _database.AddUserAsync();
            var team = await AddTeamAsPlayerAsync(me);
            var drill = await _database.AddDrillAsync(team);

            var archived = await CallAsync(s => s.ArchiveAsync(drill.Id, me.Id));

            Assert.False(archived);
            Assert.False((await ReadDrillAsync(drill.Id)).IsArchived);
        }

        [Fact]
        public async Task ArchiveAsync_AlreadyArchivedDrill_ReturnsFalse()
        {
            var me = await _database.AddUserAsync();
            var team = await AddCoachedTeamAsync(me);
            var drill = await _database.AddDrillAsync(team, isArchived: true);

            Assert.False(await CallAsync(s => s.ArchiveAsync(drill.Id, me.Id)));
        }

        // Helpers

        // Runs the service on its own context, like a single web request,
        // so the checks afterwards read what was really saved.
        private async Task<T> CallAsync<T>(Func<DrillService, Task<T>> call)
        {
            await using var db = _database.CreateContext();
            return await call(new DrillService(db));
        }

        private Task<PagedResult<Drill>> GetManagedAsync(User coach, string? search = null, int page = 1) =>
            CallAsync(s => s.GetManagedDrillsAsync(coach.Id, new DrillQueryModel { Search = search, Page = page }));

        // Adds drills named "<prefix> 01", "<prefix> 02", ... so their order by name is easy to check.
        private async Task AddNumberedDrillsAsync(Team team, string prefix, int count)
        {
            for (var i = 1; i <= count; i++)
            {
                await _database.AddDrillAsync(team, $"{prefix} {i:00}");
            }
        }

        // A team where the given user is the coach.
        private async Task<Team> AddCoachedTeamAsync(User coach, string name = "Test Team")
        {
            var team = await _database.AddTeamAsync(name);
            await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            return team;
        }

        // A team coached by someone else, where the given user is a player.
        private async Task<Team> AddTeamAsPlayerAsync(User player, string name = "Test Team")
        {
            var team = await AddCoachedTeamAsync(await _database.AddUserAsync("Other coach"), name);
            await _database.AddMembershipAsync(team, player, TeamRole.Player);
            return team;
        }

        // A player of the team logs one result for the drill.
        private async Task AddResultByPlayerAsync(Team team, Drill drill)
        {
            var player = await _database.AddUserAsync("Player");
            await _database.AddMembershipAsync(team, player, TeamRole.Player);
            var session = await _database.AddSessionAsync(player, new DateTime(2026, 11, 1));
            await _database.AddDrillResultAsync(session, drill);
        }

        private static Drill NewDrill(int id = 0, string name = "New drill") => new()
        {
            Id = id,
            Name = name,
            Category = Category.Shooting,
            Description = "Description",
            MetricType = DrillMetricType.MakesAttempts
        };

        private async Task<Drill> ReadDrillAsync(int id)
        {
            await using var db = _database.CreateContext();
            return await db.Drills.SingleAsync(d => d.Id == id);
        }

        private async Task AssertDrillCountAsync(int expected)
        {
            await using var db = _database.CreateContext();
            Assert.Equal(expected, await db.Drills.CountAsync());
        }
    }
}
