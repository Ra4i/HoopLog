namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Models;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;

    public class TeamServiceTests : IDisposable
    {
        // 8 characters from the service's alphabet (no 0, O, 1 or I).
        private const string JoinCodePattern = "^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{8}$";

        private static readonly DateTime Day = new(2026, 11, 1);

        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        // CreateAsync

        [Fact]
        public async Task CreateAsync_SavesTeamWithTrimmedNameNewCodeAndCreatorAsCoach()
        {
            var me = await _database.AddUserAsync();
            var before = DateTime.UtcNow;

            var team = await CallAsync(s => s.CreateAsync("  Hawks  ", me.Id));

            await using var db = _database.CreateContext();
            var saved = await db.Teams.Include(t => t.Memberships).SingleAsync();
            Assert.Equal(team.Id, saved.Id);
            Assert.Equal("Hawks", saved.Name);
            Assert.Matches(JoinCodePattern, saved.JoinCode);
            Assert.Equal(team.JoinCode, saved.JoinCode);
            Assert.InRange(saved.CreatedAt, before, DateTime.UtcNow);
            var membership = Assert.Single(saved.Memberships);
            Assert.Equal(me.Id, membership.UserId);
            Assert.Equal(TeamRole.Coach, membership.Role);
        }

        // JoinAsync

        [Theory]
        [InlineData("HAWKS234")]
        [InlineData("  hawks234 ")] // spaces and lower case are accepted
        public async Task JoinAsync_ValidCode_JoinsAsPlayer(string code)
        {
            var team = await AddTeamWithCoachAsync("Hawks", "HAWKS234");
            var me = await _database.AddUserAsync();

            var outcome = await CallAsync(s => s.JoinAsync(code, me.Id));

            Assert.Equal(JoinResult.Joined, outcome);
            Assert.Equal(TeamRole.Player, (await ReadMembershipAsync(team.Id, me.Id)).Role);
        }

        [Fact]
        public async Task JoinAsync_UnknownCode_ReturnsInvalidCodeAndAddsNothing()
        {
            await AddTeamWithCoachAsync("Hawks", "HAWKS234");
            var me = await _database.AddUserAsync();

            var outcome = await CallAsync(s => s.JoinAsync("WRONG234", me.Id));

            Assert.Equal(JoinResult.InvalidCode, outcome);
            await using var db = _database.CreateContext();
            Assert.False(await db.TeamMemberships.AnyAsync(m => m.UserId == me.Id));
        }

        [Fact]
        public async Task JoinAsync_AlreadyAPlayer_ReturnsAlreadyMemberAndKeepsOneMembership()
        {
            var team = await AddTeamWithCoachAsync("Hawks", "HAWKS234");
            var me = await _database.AddUserAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Player);

            var outcome = await CallAsync(s => s.JoinAsync("HAWKS234", me.Id));

            Assert.Equal(JoinResult.AlreadyMember, outcome);
            await using var db = _database.CreateContext();
            Assert.Equal(1, await db.TeamMemberships.CountAsync(m => m.UserId == me.Id));
        }

        [Fact]
        public async Task JoinAsync_CoachUsingOwnTeamsCode_ReturnsAlreadyMemberAndStaysCoach()
        {
            var me = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync("Hawks", "HAWKS234");
            await _database.AddMembershipAsync(team, me, TeamRole.Coach);

            var outcome = await CallAsync(s => s.JoinAsync("HAWKS234", me.Id));

            Assert.Equal(JoinResult.AlreadyMember, outcome);
            Assert.Equal(TeamRole.Coach, (await ReadMembershipAsync(team.Id, me.Id)).Role);
        }

        // GetMyMembershipsAsync

        [Fact]
        public async Task GetMyMembershipsAsync_ReturnsMyTeamsWithRoles_SortedByTeamName()
        {
            var me = await _database.AddUserAsync();
            var bravo = await _database.AddTeamAsync("Bravo");
            await _database.AddMembershipAsync(bravo, me, TeamRole.Coach);
            var alpha = await AddTeamWithCoachAsync("Alpha");
            await _database.AddMembershipAsync(alpha, me, TeamRole.Player);
            await AddTeamWithCoachAsync("Charlie"); // I am not a member

            var memberships = await CallAsync(s => s.GetMyMembershipsAsync(me.Id));

            Assert.Equal(
                new[] { "Alpha (Player)", "Bravo (Coach)" },
                memberships.Select(m => $"{m.Team.Name} ({m.Role})"));
        }

        // GetTeamAsync

        [Fact]
        public async Task GetTeamAsync_Coach_SeesJoinCodeAndMembersCoachesFirstThenByName()
        {
            var coach = await _database.AddUserAsync("Zed");
            var bob = await _database.AddUserAsync("Bob");
            var anna = await _database.AddUserAsync("Anna");
            var team = await _database.AddTeamAsync("Hawks", "HAWKS234");
            await _database.AddMembershipAsync(team, bob, TeamRole.Player);
            var coachMembership = await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(team, anna, TeamRole.Player);

            var details = await CallAsync(s => s.GetTeamAsync(team.Id, coach.Id));

            Assert.NotNull(details);
            Assert.Equal(team.Id, details.Id);
            Assert.Equal("Hawks", details.Name);
            Assert.True(details.IsCoach);
            Assert.Equal("HAWKS234", details.JoinCode);
            Assert.Equal(
                new[] { "Zed (Coach)", "Anna (Player)", "Bob (Player)" },
                details.Members.Select(m => $"{m.DisplayName} ({m.Role})"));
            var first = details.Members.First();
            Assert.Equal(coach.Id, first.UserId);
            Assert.Equal(coachMembership.JoinedAt, first.JoinedAt);
        }

        [Fact]
        public async Task GetTeamAsync_Player_SeesMembersButNoJoinCode()
        {
            var team = await AddTeamWithCoachAsync("Hawks", "HAWKS234");
            var me = await _database.AddUserAsync("Me");
            await _database.AddMembershipAsync(team, me, TeamRole.Player);

            var details = await CallAsync(s => s.GetTeamAsync(team.Id, me.Id));

            Assert.NotNull(details);
            Assert.False(details.IsCoach);
            Assert.Null(details.JoinCode);
            Assert.Equal(2, details.Members.Count());
        }

        [Fact]
        public async Task GetTeamAsync_NotAMember_ReturnsNull()
        {
            var team = await AddTeamWithCoachAsync("Hawks");
            var me = await _database.AddUserAsync();

            Assert.Null(await CallAsync(s => s.GetTeamAsync(team.Id, me.Id)));
        }

        // GetProgressAsync

        [Fact]
        public async Task GetProgressAsync_Coach_SeesPlayersResultsForThisTeamsDrillsOnly_Sorted()
        {
            var coach = await _database.AddUserAsync("Coach");
            var anna = await _database.AddUserAsync("Anna");
            var bob = await _database.AddUserAsync("Bob");
            var formerPlayer = await _database.AddUserAsync("Eve");
            var hawks = await _database.AddTeamAsync("Hawks");
            await _database.AddMembershipAsync(hawks, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(hawks, anna, TeamRole.Player);
            await _database.AddMembershipAsync(hawks, bob, TeamRole.Player);
            var freeThrows = await _database.AddDrillAsync(hawks, "Free throws");
            var plank = await _database.AddDrillAsync(hawks, "Plank", DrillMetricType.Duration);
            var lions = await _database.AddTeamAsync("Lions"); // the same coach also coaches Lions
            await _database.AddMembershipAsync(lions, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(lions, anna, TeamRole.Player);
            var lionsDrill = await _database.AddDrillAsync(lions, "Lions drill");

            await LogResultAsync(anna, Day, freeThrows, makes: 5, attempts: 10);
            await LogResultAsync(anna, Day.AddDays(1), freeThrows, makes: 7, attempts: 10);
            await LogResultAsync(anna, Day.AddDays(1), plank, makes: null, attempts: null, value: 60);
            await LogResultAsync(bob, Day.AddDays(2), freeThrows, makes: 3, attempts: 10);
            await LogResultAsync(coach, Day, freeThrows, makes: 9, attempts: 10);       // the coach's own result
            await LogResultAsync(anna, Day, lionsDrill, makes: 1, attempts: 1);          // another team's drill
            await LogResultAsync(formerPlayer, Day, freeThrows, makes: 2, attempts: 10); // no longer a member

            var progress = await CallAsync(s => s.GetProgressAsync(hawks.Id, coach.Id, 1));

            Assert.NotNull(progress);
            Assert.Equal(hawks.Id, progress.TeamId);
            Assert.Equal("Hawks", progress.TeamName);
            // Sorted by player name, then newest date first, then drill name.
            Assert.Equal(
                new[]
                {
                    "Anna 2026-11-02 Free throws MakesAttempts 7/10 -",
                    "Anna 2026-11-02 Plank Duration -/- 60",
                    "Anna 2026-11-01 Free throws MakesAttempts 5/10 -",
                    "Bob 2026-11-03 Free throws MakesAttempts 3/10 -"
                },
                progress.Results.Items.Select(Describe));
            Assert.Equal(1, progress.Results.Page);
            Assert.Equal(1, progress.Results.TotalPages);
        }

        [Fact]
        public async Task GetProgressAsync_SplitsResultsIntoPagesOfTenNewestFirst()
        {
            var (team, coach, player) = await AddTeamWithCoachAndPlayerAsync();
            await LogDailyResultsAsync(player, await _database.AddDrillAsync(team), 12);

            var first = await GetProgressPageAsync(team, coach, 1);
            var second = await GetProgressPageAsync(team, coach, 2);

            Assert.Equal(Enumerable.Range(2, 10).Reverse().Select(i => Day.AddDays(i)), first.Results.Items.Select(r => r.Date));
            Assert.Equal(new[] { Day.AddDays(1), Day }, second.Results.Items.Select(r => r.Date));
            Assert.Equal(2, first.Results.TotalPages);
            Assert.Equal(2, second.Results.TotalPages);
            Assert.Equal(2, second.Results.Page);
            Assert.Equal("Hawks", second.TeamName);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-1, 1)]
        [InlineData(2, 2)]
        [InlineData(99, 2)]
        public async Task GetProgressAsync_PageOutsideTheRange_IsMovedToTheNearestPage(int requested, int expected)
        {
            var (team, coach, player) = await AddTeamWithCoachAndPlayerAsync();
            await LogDailyResultsAsync(player, await _database.AddDrillAsync(team), 12);

            var progress = await GetProgressPageAsync(team, coach, requested);

            Assert.Equal(expected, progress.Results.Page);
            Assert.Equal(expected == 1 ? Day.AddDays(11) : Day.AddDays(1), progress.Results.Items[0].Date);
        }

        [Fact]
        public async Task GetProgressAsync_NoResults_ReturnsOneEmptyPage()
        {
            var (team, coach, _) = await AddTeamWithCoachAndPlayerAsync();

            var progress = await GetProgressPageAsync(team, coach, 1);

            Assert.Equal("Hawks", progress.TeamName);
            Assert.Empty(progress.Results.Items);
            Assert.Equal(1, progress.Results.Page);
            Assert.Equal(1, progress.Results.TotalPages);
        }

        [Fact]
        public async Task GetProgressAsync_CountsPagesFromTheResultsTheCoachMaySeeOnly()
        {
            var (team, coach, player) = await AddTeamWithCoachAndPlayerAsync();
            var drill = await _database.AddDrillAsync(team);
            await LogDailyResultsAsync(player, drill, 10);
            // Not shown on this team's page: the coach's own results, results of someone who is not
            // a player of the team, and the player's results for another team's drill.
            await LogDailyResultsAsync(coach, drill, 3);
            await LogDailyResultsAsync(await _database.AddUserAsync("Not a member"), drill, 3);
            var lions = await _database.AddTeamAsync("Lions");
            await _database.AddMembershipAsync(lions, player, TeamRole.Player);
            await LogDailyResultsAsync(player, await _database.AddDrillAsync(lions), 3);

            var progress = await GetProgressPageAsync(team, coach, 2);

            Assert.Equal(1, progress.Results.TotalPages);
            Assert.Equal(1, progress.Results.Page);
            Assert.Equal(10, progress.Results.Items.Count);
        }

        [Fact]
        public async Task GetProgressAsync_ManyResultsOfTheSameDrillOnTheSameDay_ShowsEachOnExactlyOnePage()
        {
            var (team, coach, player) = await AddTeamWithCoachAndPlayerAsync();
            var plank = await _database.AddDrillAsync(team, "Plank", DrillMetricType.Duration);
            for (var seconds = 1; seconds <= 11; seconds++)
            {
                await LogResultAsync(player, Day, plank, makes: null, attempts: null, value: seconds);
            }

            var first = await GetProgressPageAsync(team, coach, 1);
            var second = await GetProgressPageAsync(team, coach, 2);

            // Same player, date and drill: shown in the order they were logged.
            Assert.Equal(
                Enumerable.Range(1, 11).Select(seconds => (int?)seconds),
                first.Results.Items.Concat(second.Results.Items).Select(r => r.Value));
        }

        [Fact]
        public async Task GetProgressAsync_PlayerOfTeam_ReturnsNull()
        {
            var team = await AddTeamWithCoachAsync("Hawks");
            var me = await _database.AddUserAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Player);

            Assert.Null(await CallAsync(s => s.GetProgressAsync(team.Id, me.Id, 1)));
        }

        [Fact]
        public async Task GetProgressAsync_CoachOfAnotherTeam_ReturnsNull()
        {
            var hawks = await AddTeamWithCoachAsync("Hawks");
            var me = await _database.AddUserAsync();
            var myTeam = await _database.AddTeamAsync("Lions");
            await _database.AddMembershipAsync(myTeam, me, TeamRole.Coach);

            Assert.Null(await CallAsync(s => s.GetProgressAsync(hawks.Id, me.Id, 1)));
        }

        // IsCoachAsync

        [Fact]
        public async Task IsCoachAsync_IsTrueOnlyForACoachOfThatTeam()
        {
            var me = await _database.AddUserAsync();
            var coached = await _database.AddTeamAsync("Coached");
            await _database.AddMembershipAsync(coached, me, TeamRole.Coach);
            var played = await AddTeamWithCoachAsync("Played");
            await _database.AddMembershipAsync(played, me, TeamRole.Player);
            var foreign = await AddTeamWithCoachAsync("Foreign");

            Assert.True(await CallAsync(s => s.IsCoachAsync(coached.Id, me.Id)));
            Assert.False(await CallAsync(s => s.IsCoachAsync(played.Id, me.Id)));
            Assert.False(await CallAsync(s => s.IsCoachAsync(foreign.Id, me.Id)));
        }

        // RotateCodeAsync

        [Fact]
        public async Task RotateCodeAsync_Coach_SavesAndReturnsANewCode()
        {
            var me = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync("Hawks", "HAWKS234");
            await _database.AddMembershipAsync(team, me, TeamRole.Coach);

            var newCode = await CallAsync(s => s.RotateCodeAsync(team.Id, me.Id));

            Assert.NotNull(newCode);
            Assert.NotEqual("HAWKS234", newCode);
            Assert.Matches(JoinCodePattern, newCode);
            Assert.Equal(newCode, (await ReadTeamAsync(team.Id)).JoinCode);
        }

        [Fact]
        public async Task RotateCodeAsync_Player_ReturnsNullAndKeepsTheCode()
        {
            var team = await AddTeamWithCoachAsync("Hawks", "HAWKS234");
            var me = await _database.AddUserAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Player);

            Assert.Null(await CallAsync(s => s.RotateCodeAsync(team.Id, me.Id)));
            Assert.Equal("HAWKS234", (await ReadTeamAsync(team.Id)).JoinCode);
        }

        // RemoveMemberAsync

        [Fact]
        public async Task RemoveMemberAsync_CoachRemovesPlayer_RemovesOnlyThatMembership()
        {
            var coach = await _database.AddUserAsync();
            var player = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(team, player, TeamRole.Player);
            var otherTeam = await AddTeamWithCoachAsync("Other team");
            await _database.AddMembershipAsync(otherTeam, player, TeamRole.Player);

            var removed = await CallAsync(s => s.RemoveMemberAsync(team.Id, player.Id, coach.Id));

            Assert.True(removed);
            await using var db = _database.CreateContext();
            Assert.False(await db.TeamMemberships.AnyAsync(m => m.TeamId == team.Id && m.UserId == player.Id));
            Assert.True(await db.TeamMemberships.AnyAsync(m => m.TeamId == otherTeam.Id && m.UserId == player.Id));
            Assert.True(await db.TeamMemberships.AnyAsync(m => m.TeamId == team.Id && m.UserId == coach.Id));
            Assert.True(await db.Users.AnyAsync(u => u.Id == player.Id));
        }

        [Fact]
        public async Task RemoveMemberAsync_CoachRemovesAnotherCoach_IsAllowed()
        {
            var me = await _database.AddUserAsync();
            var otherCoach = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Coach);
            await _database.AddMembershipAsync(team, otherCoach, TeamRole.Coach);

            var removed = await CallAsync(s => s.RemoveMemberAsync(team.Id, otherCoach.Id, me.Id));

            Assert.True(removed);
            await AssertMemberCountAsync(team, 1);
        }

        [Fact]
        public async Task RemoveMemberAsync_RemovingYourself_ReturnsFalse()
        {
            var me = await _database.AddUserAsync();
            var otherCoach = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Coach);
            await _database.AddMembershipAsync(team, otherCoach, TeamRole.Coach);

            var removed = await CallAsync(s => s.RemoveMemberAsync(team.Id, me.Id, me.Id));

            Assert.False(removed);
            await AssertMemberCountAsync(team, 2);
        }

        [Fact]
        public async Task RemoveMemberAsync_RequesterIsAPlayer_ReturnsFalse()
        {
            var team = await AddTeamWithCoachAsync();
            var me = await _database.AddUserAsync();
            var otherPlayer = await _database.AddUserAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Player);
            await _database.AddMembershipAsync(team, otherPlayer, TeamRole.Player);

            var removed = await CallAsync(s => s.RemoveMemberAsync(team.Id, otherPlayer.Id, me.Id));

            Assert.False(removed);
            await AssertMemberCountAsync(team, 3);
        }

        [Fact]
        public async Task RemoveMemberAsync_UserNotInThisTeam_ReturnsFalseAndKeepsTheirOtherTeam()
        {
            var me = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Coach);
            var stranger = await _database.AddUserAsync();
            var strangersTeam = await AddTeamWithCoachAsync("Other team");
            await _database.AddMembershipAsync(strangersTeam, stranger, TeamRole.Player);

            var removed = await CallAsync(s => s.RemoveMemberAsync(team.Id, stranger.Id, me.Id));

            Assert.False(removed);
            await AssertMemberCountAsync(strangersTeam, 2);
        }

        // Helpers

        // Runs the service on its own context, like a single web request,
        // so the checks afterwards read what was really saved.
        private async Task<T> CallAsync<T>(Func<TeamService, Task<T>> call)
        {
            await using var db = _database.CreateContext();
            return await call(new TeamService(db));
        }

        // A team with its own coach, who is not the user under test.
        private async Task<Team> AddTeamWithCoachAsync(string name = "Test Team", string? joinCode = null)
        {
            var team = await _database.AddTeamAsync(name, joinCode);
            var coach = await _database.AddUserAsync("Team coach");
            await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            return team;
        }

        // The player logs one result for the drill in a new session on that date.
        private async Task LogResultAsync(
            User player, DateTime date, Drill drill, int? makes, int? attempts, int? value = null)
        {
            var session = await _database.AddSessionAsync(player, date);
            await _database.AddDrillResultAsync(session, drill, makes, attempts, value);
        }

        // A team "Hawks" with a coach and one player, "Anna".
        private async Task<(Team Team, User Coach, User Player)> AddTeamWithCoachAndPlayerAsync()
        {
            var coach = await _database.AddUserAsync("Coach");
            var player = await _database.AddUserAsync("Anna");
            var team = await _database.AddTeamAsync("Hawks");
            await _database.AddMembershipAsync(team, coach, TeamRole.Coach);
            await _database.AddMembershipAsync(team, player, TeamRole.Player);
            return (team, coach, player);
        }

        // The user logs one result for the drill on each of the given number of days, starting on Day.
        private async Task LogDailyResultsAsync(User user, Drill drill, int days)
        {
            for (var i = 0; i < days; i++)
            {
                await LogResultAsync(user, Day.AddDays(i), drill, makes: 5, attempts: 10);
            }
        }

        private async Task<TeamProgressViewModel> GetProgressPageAsync(Team team, User coach, int page)
        {
            var progress = await CallAsync(s => s.GetProgressAsync(team.Id, coach.Id, page));
            Assert.NotNull(progress);
            return progress;
        }

        private static string Describe(PlayerDrillResultViewModel r) =>
            $"{r.PlayerName} {r.Date:yyyy-MM-dd} {r.DrillName} {r.MetricType} " +
            $"{r.Makes?.ToString() ?? "-"}/{r.Attempts?.ToString() ?? "-"} {r.Value?.ToString() ?? "-"}";

        private async Task<Team> ReadTeamAsync(int teamId)
        {
            await using var db = _database.CreateContext();
            return await db.Teams.SingleAsync(t => t.Id == teamId);
        }

        private async Task<TeamMembership> ReadMembershipAsync(int teamId, string userId)
        {
            await using var db = _database.CreateContext();
            return await db.TeamMemberships.SingleAsync(m => m.TeamId == teamId && m.UserId == userId);
        }

        private async Task AssertMemberCountAsync(Team team, int expected)
        {
            await using var db = _database.CreateContext();
            Assert.Equal(expected, await db.TeamMemberships.CountAsync(m => m.TeamId == team.Id));
        }
    }
}
