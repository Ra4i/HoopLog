namespace HoopLog.Tests.Services
{
    using HoopLog.Data.Models;
    using HoopLog.Data.Models.Enums;
    using HoopLog.Services;
    using HoopLog.Services.Models;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;

    public class SessionServiceTests : IDisposable
    {
        private static readonly DateTime Day = new(2026, 11, 1);

        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        // CreateAsync

        [Fact]
        public async Task CreateAsync_SavesSessionOwnedByCallingUser()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var session = new TrainingSession
            {
                Date = Day,
                DurationMinutes = 45,
                Location = "Main gym",
                OwnerId = other.Id // must be replaced by the calling user
            };

            await using (var db = _database.CreateContext())
            {
                await new SessionService(db).CreateAsync(session, me.Id);
            }

            await using var check = _database.CreateContext();
            var saved = await check.TrainingSessions.SingleAsync();
            Assert.Equal(me.Id, saved.OwnerId);
            Assert.Equal(Day, saved.Date);
            Assert.Equal(45, saved.DurationMinutes);
            Assert.Equal("Main gym", saved.Location);
        }

        // GetByIdAsync

        [Fact]
        public async Task GetByIdAsync_OwnSession_ReturnsItWithDrillResultsAndDrills()
        {
            var (me, drill) = await AddPlayerWithDrillAsync("Free throws");
            var session = await _database.AddSessionAsync(me, Day);
            await _database.AddDrillResultAsync(session, drill);

            var found = await CallAsync(s => s.GetByIdAsync(session.Id, me.Id));

            Assert.NotNull(found);
            var result = Assert.Single(found.DrillResults);
            Assert.Equal("Free throws", result.Drill.Name);
        }

        [Fact]
        public async Task GetByIdAsync_AnotherUsersSession_ReturnsNull()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);

            Assert.Null(await CallAsync(s => s.GetByIdAsync(othersSession.Id, me.Id)));
        }

        // UpdateAsync

        [Fact]
        public async Task UpdateAsync_OwnSession_SavesEditableFields()
        {
            var me = await _database.AddUserAsync();
            var session = await _database.AddSessionAsync(me, Day, "Old gym", "Old notes");

            var updated = await CallAsync(s => s.UpdateAsync(new TrainingSession
            {
                Id = session.Id,
                Date = Day.AddDays(3),
                DurationMinutes = 90,
                Location = "New gym",
                Notes = "New notes"
            }, me.Id));

            Assert.True(updated);
            await using var db = _database.CreateContext();
            var saved = await db.TrainingSessions.SingleAsync();
            Assert.Equal(Day.AddDays(3), saved.Date);
            Assert.Equal(90, saved.DurationMinutes);
            Assert.Equal("New gym", saved.Location);
            Assert.Equal("New notes", saved.Notes);
            Assert.Equal(me.Id, saved.OwnerId);
        }

        [Fact]
        public async Task UpdateAsync_AnotherUsersSession_ReturnsFalseAndChangesNothing()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day, "Their gym");

            var updated = await CallAsync(s => s.UpdateAsync(new TrainingSession
            {
                Id = othersSession.Id,
                Date = Day.AddDays(1),
                DurationMinutes = 1,
                Location = "Changed"
            }, me.Id));

            Assert.False(updated);
            await using var db = _database.CreateContext();
            var saved = await db.TrainingSessions.SingleAsync();
            Assert.Equal("Their gym", saved.Location);
            Assert.Equal(60, saved.DurationMinutes);
        }

        // DeleteAsync

        [Fact]
        public async Task DeleteAsync_OwnSession_RemovesSessionAndItsDrillResults()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var session = await _database.AddSessionAsync(me, Day);
            await _database.AddDrillResultAsync(session, drill);

            var deleted = await CallAsync(s => s.DeleteAsync(session.Id, me.Id));

            Assert.True(deleted);
            await using var db = _database.CreateContext();
            Assert.False(await db.TrainingSessions.AnyAsync());
            Assert.False(await db.DrillResults.AnyAsync());
            Assert.True(await db.Drills.AnyAsync()); // the drill itself is not deleted
        }

        [Fact]
        public async Task DeleteAsync_AnotherUsersSession_ReturnsFalseAndKeepsIt()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);

            var deleted = await CallAsync(s => s.DeleteAsync(othersSession.Id, me.Id));

            Assert.False(deleted);
            await using var db = _database.CreateContext();
            Assert.True(await db.TrainingSessions.AnyAsync(x => x.Id == othersSession.Id));
        }

        // GetSessionsAsync

        [Fact]
        public async Task GetSessionsAsync_ReturnsOnlyOwnSessions_NewestFirst()
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            var older = await _database.AddSessionAsync(me, Day);
            var sameDayFirst = await _database.AddSessionAsync(me, Day.AddDays(5));
            var sameDaySecond = await _database.AddSessionAsync(me, Day.AddDays(5));
            await _database.AddSessionAsync(other, Day.AddDays(1));

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel()));

            // On the same date, the session that was added later (higher id) comes first.
            Assert.Equal(new[] { sameDaySecond.Id, sameDayFirst.Id, older.Id }, page.Items.Select(x => x.Id));
            Assert.Equal(1, page.Page);
            Assert.Equal(1, page.TotalPages);
        }

        [Theory]
        [InlineData("gym", "Main gym")]        // matches Location
        [InlineData("free throws", "Park")]    // matches Notes
        [InlineData("  gym  ", "Main gym")]    // surrounding spaces are ignored
        public async Task GetSessionsAsync_Search_MatchesOwnLocationOrNotes(string search, string expectedLocation)
        {
            var me = await _database.AddUserAsync();
            var other = await _database.AddUserAsync();
            await _database.AddSessionAsync(me, Day, "Main gym");
            await _database.AddSessionAsync(me, Day.AddDays(1), "Park", "Worked on free throws");
            await _database.AddSessionAsync(me, Day.AddDays(2), "Home", "Rest day");
            await _database.AddSessionAsync(other, Day, "Main gym", "free throws"); // matches, but not mine

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel { Search = search }));

            Assert.Equal(expectedLocation, Assert.Single(page.Items).Location);
        }

        [Fact]
        public async Task GetSessionsAsync_BlankSearch_DoesNotFilter()
        {
            var me = await _database.AddUserAsync();
            await _database.AddSessionAsync(me, Day, "Main gym");
            await _database.AddSessionAsync(me, Day.AddDays(1), "Park");

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel { Search = "   " }));

            Assert.Equal(2, page.Items.Count);
        }

        [Fact]
        public async Task GetSessionsAsync_DateFilter_IncludesBothEndDays()
        {
            var me = await _database.AddUserAsync();
            foreach (var offset in new[] { 0, 9, 19, 29 })
            {
                await _database.AddSessionAsync(me, Day.AddDays(offset));
            }

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel
            {
                From = Day.AddDays(9),
                To = Day.AddDays(19)
            }));

            Assert.Equal(new[] { Day.AddDays(19), Day.AddDays(9) }, page.Items.Select(x => x.Date));
        }

        [Fact]
        public async Task GetSessionsAsync_SecondPage_ReturnsTheNextTenSessions()
        {
            var me = await _database.AddUserAsync();
            await AddDailySessionsAsync(me, 25);

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel { Page = 2 }));

            Assert.Equal(2, page.Page);
            Assert.Equal(3, page.TotalPages);
            Assert.Equal(SessionService.PageSize, page.Items.Count);
            // Newest first: page 1 holds days 24 to 15, page 2 holds days 14 to 5.
            Assert.Equal(Day.AddDays(14), page.Items.First().Date);
            Assert.Equal(Day.AddDays(5), page.Items.Last().Date);
        }

        [Theory]
        [InlineData(0, 1, 10)]
        [InlineData(-3, 1, 10)]
        [InlineData(3, 3, 5)]
        [InlineData(99, 3, 5)]
        public async Task GetSessionsAsync_Page_IsClampedBetweenFirstAndLastPage(
            int requestedPage, int expectedPage, int expectedCount)
        {
            var me = await _database.AddUserAsync();
            await AddDailySessionsAsync(me, 25);

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel { Page = requestedPage }));

            Assert.Equal(expectedPage, page.Page);
            Assert.Equal(3, page.TotalPages);
            Assert.Equal(expectedCount, page.Items.Count);
        }

        [Fact]
        public async Task GetSessionsAsync_NoSessions_ReturnsEmptyFirstPage()
        {
            var me = await _database.AddUserAsync();

            var page = await CallAsync(s => s.GetSessionsAsync(me.Id, new SessionQueryModel { Page = 5 }));

            Assert.Empty(page.Items);
            Assert.Equal(1, page.Page);
            Assert.Equal(1, page.TotalPages);
        }

        // AddDrillResultAsync

        [Fact]
        public async Task AddDrillResultAsync_OwnSessionAndDrillFromMyTeam_SavesResult()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var session = await _database.AddSessionAsync(me, Day);

            var added = await CallAsync(s => s.AddDrillResultAsync(
                new DrillResult { SessionId = session.Id, DrillId = drill.Id, Makes = 7, Attempts = 10 }, me.Id));

            Assert.True(added);
            await using var db = _database.CreateContext();
            var saved = await db.DrillResults.SingleAsync();
            Assert.Equal(session.Id, saved.SessionId);
            Assert.Equal(drill.Id, saved.DrillId);
            Assert.Equal(7, saved.Makes);
            Assert.Equal(10, saved.Attempts);
        }

        [Fact]
        public async Task AddDrillResultAsync_AnotherUsersSession_ReturnsFalse()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);

            var added = await CallAsync(s => s.AddDrillResultAsync(
                new DrillResult { SessionId = othersSession.Id, DrillId = drill.Id, Makes = 1, Attempts = 1 }, me.Id));

            Assert.False(added);
            await AssertDrillResultCountAsync(0);
        }

        [Fact]
        public async Task AddDrillResultAsync_DrillFromATeamIAmNotIn_ReturnsFalse()
        {
            var (me, _) = await AddPlayerWithDrillAsync();
            var session = await _database.AddSessionAsync(me, Day);
            var otherTeam = await _database.AddTeamAsync("Other team");
            var otherTeamsDrill = await _database.AddDrillAsync(otherTeam);

            var added = await CallAsync(s => s.AddDrillResultAsync(
                new DrillResult { SessionId = session.Id, DrillId = otherTeamsDrill.Id, Makes = 1, Attempts = 1 }, me.Id));

            Assert.False(added);
            await AssertDrillResultCountAsync(0);
        }

        [Fact]
        public async Task AddDrillResultAsync_ArchivedDrill_ReturnsFalse()
        {
            var me = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, me, TeamRole.Player);
            var archivedDrill = await _database.AddDrillAsync(team, isArchived: true);
            var session = await _database.AddSessionAsync(me, Day);

            var added = await CallAsync(s => s.AddDrillResultAsync(
                new DrillResult { SessionId = session.Id, DrillId = archivedDrill.Id, Makes = 1, Attempts = 1 }, me.Id));

            Assert.False(added);
            await AssertDrillResultCountAsync(0);
        }

        // GetDrillResultByIdAsync

        [Fact]
        public async Task GetDrillResultByIdAsync_OwnResult_ReturnsItWithDrill()
        {
            var (me, drill) = await AddPlayerWithDrillAsync("Free throws");
            var session = await _database.AddSessionAsync(me, Day);
            var result = await _database.AddDrillResultAsync(session, drill, makes: 6, attempts: 9);

            var found = await CallAsync(s => s.GetDrillResultByIdAsync(result.Id, me.Id));

            Assert.NotNull(found);
            Assert.Equal(6, found.Makes);
            Assert.Equal("Free throws", found.Drill.Name);
        }

        [Fact]
        public async Task GetDrillResultByIdAsync_AnotherUsersResult_ReturnsNull()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);
            var othersResult = await _database.AddDrillResultAsync(othersSession, drill);

            Assert.Null(await CallAsync(s => s.GetDrillResultByIdAsync(othersResult.Id, me.Id)));
        }

        // UpdateDrillResultAsync

        [Fact]
        public async Task UpdateDrillResultAsync_OwnResult_SavesNewValues()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var session = await _database.AddSessionAsync(me, Day);
            var result = await _database.AddDrillResultAsync(session, drill, makes: 5, attempts: 10);

            var updated = await CallAsync(s => s.UpdateDrillResultAsync(new DrillResult
            {
                Id = result.Id,
                SessionId = session.Id,
                Makes = 8,
                Attempts = 12,
                Value = 3,
                Notes = "Better"
            }, me.Id));

            Assert.True(updated);
            await using var db = _database.CreateContext();
            var saved = await db.DrillResults.SingleAsync();
            Assert.Equal(8, saved.Makes);
            Assert.Equal(12, saved.Attempts);
            Assert.Equal(3, saved.Value);
            Assert.Equal("Better", saved.Notes);
        }

        [Fact]
        public async Task UpdateDrillResultAsync_AnotherUsersResult_ReturnsFalseAndChangesNothing()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);
            var othersResult = await _database.AddDrillResultAsync(othersSession, drill, makes: 5, attempts: 10);

            var updated = await CallAsync(s => s.UpdateDrillResultAsync(new DrillResult
            {
                Id = othersResult.Id,
                SessionId = othersSession.Id,
                Makes = 0,
                Attempts = 0
            }, me.Id));

            Assert.False(updated);
            await AssertResultUnchangedAsync(othersResult.Id, makes: 5, attempts: 10);
        }

        [Fact]
        public async Task UpdateDrillResultAsync_ResultFromADifferentSession_ReturnsFalse()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var sessionWithResult = await _database.AddSessionAsync(me, Day);
            var otherSession = await _database.AddSessionAsync(me, Day.AddDays(1));
            var result = await _database.AddDrillResultAsync(sessionWithResult, drill, makes: 5, attempts: 10);

            var updated = await CallAsync(s => s.UpdateDrillResultAsync(new DrillResult
            {
                Id = result.Id,
                SessionId = otherSession.Id,
                Makes = 0,
                Attempts = 0
            }, me.Id));

            Assert.False(updated);
            await AssertResultUnchangedAsync(result.Id, makes: 5, attempts: 10);
        }

        // DeleteDrillResultAsync

        [Fact]
        public async Task DeleteDrillResultAsync_OwnResult_RemovesOnlyTheResult()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var session = await _database.AddSessionAsync(me, Day);
            var result = await _database.AddDrillResultAsync(session, drill);

            var deleted = await CallAsync(s => s.DeleteDrillResultAsync(session.Id, result.Id, me.Id));

            Assert.True(deleted);
            await AssertDrillResultCountAsync(0);
            await using var db = _database.CreateContext();
            Assert.True(await db.TrainingSessions.AnyAsync(x => x.Id == session.Id));
        }

        [Fact]
        public async Task DeleteDrillResultAsync_AnotherUsersResult_ReturnsFalseAndKeepsIt()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var other = await _database.AddUserAsync();
            var othersSession = await _database.AddSessionAsync(other, Day);
            var othersResult = await _database.AddDrillResultAsync(othersSession, drill);

            var deleted = await CallAsync(s => s.DeleteDrillResultAsync(othersSession.Id, othersResult.Id, me.Id));

            Assert.False(deleted);
            await AssertDrillResultCountAsync(1);
        }

        [Fact]
        public async Task DeleteDrillResultAsync_ResultFromADifferentSession_ReturnsFalseAndKeepsIt()
        {
            var (me, drill) = await AddPlayerWithDrillAsync();
            var sessionWithResult = await _database.AddSessionAsync(me, Day);
            var otherSession = await _database.AddSessionAsync(me, Day.AddDays(1));
            var result = await _database.AddDrillResultAsync(sessionWithResult, drill);

            var deleted = await CallAsync(s => s.DeleteDrillResultAsync(otherSession.Id, result.Id, me.Id));

            Assert.False(deleted);
            await AssertDrillResultCountAsync(1);
        }

        // Helpers

        // Runs the service on its own context, like a single web request,
        // so the checks afterwards read what was really saved.
        private async Task<T> CallAsync<T>(Func<SessionService, Task<T>> call)
        {
            await using var db = _database.CreateContext();
            return await call(new SessionService(db));
        }

        // A user who plays in a team that has one active drill.
        private async Task<(User User, Drill Drill)> AddPlayerWithDrillAsync(string drillName = "Test Drill")
        {
            var user = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            await _database.AddMembershipAsync(team, user, TeamRole.Player);
            var drill = await _database.AddDrillAsync(team, drillName);
            return (user, drill);
        }

        // One session per day, starting at Day.
        private async Task AddDailySessionsAsync(User owner, int count)
        {
            for (var i = 0; i < count; i++)
            {
                await _database.AddSessionAsync(owner, Day.AddDays(i));
            }
        }

        private async Task AssertDrillResultCountAsync(int expected)
        {
            await using var db = _database.CreateContext();
            Assert.Equal(expected, await db.DrillResults.CountAsync());
        }

        private async Task AssertResultUnchangedAsync(int resultId, int makes, int attempts)
        {
            await using var db = _database.CreateContext();
            var saved = await db.DrillResults.SingleAsync(r => r.Id == resultId);
            Assert.Equal(makes, saved.Makes);
            Assert.Equal(attempts, saved.Attempts);
        }
    }
}
