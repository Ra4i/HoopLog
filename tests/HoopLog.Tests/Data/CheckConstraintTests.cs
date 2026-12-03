namespace HoopLog.Tests.Data
{
    using System.Text.RegularExpressions;
    using HoopLog.Data.Models;
    using HoopLog.Tests.Infrastructure;
    using Microsoft.EntityFrameworkCore;

    // The check constraints are part of the model, so the test database has them as well. These tests
    // save rows straight through the DbContext, without the app's validation, and expect the database
    // itself to refuse impossible numbers and to name the rule that was broken.
    public class CheckConstraintTests : IDisposable
    {
        private readonly TestDatabase _database = new();

        public void Dispose() => _database.Dispose();

        // TrainingSessions

        [Theory]
        [InlineData(0)]
        [InlineData(-30)]
        public async Task TrainingSession_DurationOfZeroOrLess_IsRejected(int minutes)
        {
            var owner = await _database.AddUserAsync();

            await AssertRejectedAsync(NewSession(owner, minutes), "CK_TrainingSessions_DurationMinutes");

            await using var db = _database.CreateContext();
            Assert.Equal(0, await db.TrainingSessions.CountAsync());
        }

        [Fact]
        public async Task TrainingSession_DurationOfOneMinute_IsSaved()
        {
            var owner = await _database.AddUserAsync();

            await SaveAsync(NewSession(owner, 1));

            await using var db = _database.CreateContext();
            Assert.Equal(1, (await db.TrainingSessions.SingleAsync()).DurationMinutes);
        }

        // DrillResults

        [Theory]
        [InlineData(-1, 10, null, "CK_DrillResults_Makes")]
        [InlineData(null, -1, null, "CK_DrillResults_Attempts")]
        [InlineData(11, 10, null, "CK_DrillResults_MakesNotAboveAttempts")]
        [InlineData(null, null, -1, "CK_DrillResults_Value")]
        public async Task DrillResult_ImpossibleNumbers_AreRejectedByTheMatchingRule(
            int? makes, int? attempts, int? value, string constraint)
        {
            var (session, drill) = await AddSessionAndDrillAsync();

            await AssertRejectedAsync(NewResult(session, drill, makes, attempts, value), constraint);

            await using var db = _database.CreateContext();
            Assert.Equal(0, await db.DrillResults.CountAsync());
        }

        [Theory]
        [InlineData(0, 0, null)]       // the lowest counts
        [InlineData(10, 10, null)]     // every attempt made
        [InlineData(null, null, 0)]    // a value of zero
        [InlineData(null, null, null)] // nothing recorded: a NULL passes every check
        public async Task DrillResult_PossibleNumbers_AreSaved(int? makes, int? attempts, int? value)
        {
            var (session, drill) = await AddSessionAndDrillAsync();

            await SaveAsync(NewResult(session, drill, makes, attempts, value));

            await using var db = _database.CreateContext();
            var saved = await db.DrillResults.SingleAsync();
            Assert.Equal((makes, attempts, value), (saved.Makes, saved.Attempts, saved.Value));
        }

        [Fact]
        public async Task DrillResult_ChangedToMoreMakesThanAttempts_IsRejectedAndKeepsTheSavedNumbers()
        {
            var (session, drill) = await AddSessionAndDrillAsync();
            var result = await _database.AddDrillResultAsync(session, drill, makes: 5, attempts: 10);

            await using (var db = _database.CreateContext())
            {
                var stored = await db.DrillResults.SingleAsync(r => r.Id == result.Id);
                stored.Makes = 12;
                var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
                Assert.Equal("CK_DrillResults_MakesNotAboveAttempts", BrokenConstraint(error));
            }

            await using var check = _database.CreateContext();
            Assert.Equal(5, (await check.DrillResults.SingleAsync()).Makes);
        }

        // Helpers

        private async Task<(TrainingSession Session, Drill Drill)> AddSessionAndDrillAsync()
        {
            var player = await _database.AddUserAsync();
            var team = await _database.AddTeamAsync();
            var drill = await _database.AddDrillAsync(team);
            var session = await _database.AddSessionAsync(player, new DateTime(2026, 11, 1));
            return (session, drill);
        }

        private static TrainingSession NewSession(User owner, int minutes) => new()
        {
            OwnerId = owner.Id,
            Date = new DateTime(2026, 11, 1),
            DurationMinutes = minutes
        };

        private static DrillResult NewResult(TrainingSession session, Drill drill, int? makes, int? attempts, int? value) => new()
        {
            SessionId = session.Id,
            DrillId = drill.Id,
            Makes = makes,
            Attempts = attempts,
            Value = value
        };

        private async Task SaveAsync(object entity)
        {
            await using var db = _database.CreateContext();
            db.Add(entity);
            await db.SaveChangesAsync();
        }

        private async Task AssertRejectedAsync(object entity, string constraint)
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(entity));
            Assert.Equal(constraint, BrokenConstraint(error));
        }

        // SQLite reports a broken check as "CHECK constraint failed: <name>".
        private static string BrokenConstraint(DbUpdateException error) =>
            Regex.Match(error.InnerException?.Message ?? "", @"CHECK constraint failed: (\w+)").Groups[1].Value;
    }
}
