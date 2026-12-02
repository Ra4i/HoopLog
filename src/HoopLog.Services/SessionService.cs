namespace HoopLog.Services
{
    using Data;
    using Data.Models;
    using Microsoft.EntityFrameworkCore;
    using HoopLog.Services.Models;

    public class SessionService : ISessionService
    {
        public const int PageSize = 10;

        private readonly HoopLogDbContext _db;

        public SessionService(HoopLogDbContext db)
        {
            _db = db;
        }

        public async Task CreateAsync(TrainingSession session, string userId)
        {
            session.OwnerId = userId;
            _db.TrainingSessions.Add(session);
            await _db.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(int id, string userId)
        {
            var session = await _db.TrainingSessions
                .FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == userId);
            if (session is null) return false;
            _db.TrainingSessions.Remove(session);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<PagedResult<TrainingSession>> GetSessionsAsync(string userId, SessionQueryModel query)
        {
            var sessions = _db.TrainingSessions
                .AsNoTracking()
                .Where(s => s.OwnerId == userId);

            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                sessions = sessions.Where(s =>
                    (s.Location != null && s.Location.Contains(search)) ||
                    (s.Notes != null && s.Notes.Contains(search)));
            }

            if (query.From is { } from)
                sessions = sessions.Where(s => s.Date >= from.Date);

            // Session dates are stored without a time, so this includes the whole end day.
            if (query.To is { } to)
                sessions = sessions.Where(s => s.Date <= to.Date);

            var totalCount = await sessions.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            var page = Math.Clamp(query.Page, 1, totalPages);

            var items = await sessions
                .OrderByDescending(s => s.Date)
                .ThenByDescending(s => s.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return new PagedResult<TrainingSession>(items, page, totalPages);
        }

        public async Task<TrainingSession?> GetByIdAsync(int id, string userId)
        {
            return await _db.TrainingSessions
                .AsNoTracking()
                .Include(s => s.DrillResults)
                .ThenInclude(result => result.Drill)
                .FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == userId);
        }

        public async Task<bool> UpdateAsync(TrainingSession newSession, string userId)
        {
            var session = await _db.TrainingSessions
                .FirstOrDefaultAsync(s => s.Id == newSession.Id && s.OwnerId == userId);
            if (session is null) return false;
            session.Date = newSession.Date;
            session.DurationMinutes = newSession.DurationMinutes;
            session.Location = newSession.Location;
            session.Notes = newSession.Notes;
            await _db.SaveChangesAsync();
            return true;
        }
        public async Task<bool> AddDrillResultAsync(DrillResult result, string userId)
        {
            var ownsSession = await _db.TrainingSessions
                .AnyAsync(s => s.Id == result.SessionId && s.OwnerId == userId);
            if (!ownsSession) return false;

            var canUseDrill = await _db.Drills
                .AnyAsync(d => d.Id == result.DrillId && !d.IsArchived &&
                    d.Team.Memberships.Any(m => m.UserId == userId));
            if (!canUseDrill) return false;

            _db.DrillResults.Add(result);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<DrillResult?> GetDrillResultByIdAsync(int id, string userId)
        {
            return await _db.DrillResults
                .AsNoTracking()
                .Include(dr => dr.Drill)
                .FirstOrDefaultAsync(dr => dr.Id == id && dr.TrainingSession.OwnerId == userId);
        }

        public async Task<bool> UpdateDrillResultAsync(DrillResult newResult, string userId)
        {
            var result = await _db.DrillResults
                .FirstOrDefaultAsync(dr => dr.Id == newResult.Id && dr.SessionId == newResult.SessionId &&
                    dr.TrainingSession.OwnerId == userId);
            if (result is null) return false;

            result.Makes = newResult.Makes;
            result.Attempts = newResult.Attempts;
            result.Value = newResult.Value;
            result.Notes = newResult.Notes;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteDrillResultAsync(int sessionId, int id, string userId)
        {
            var result = await _db.DrillResults
                .FirstOrDefaultAsync(r => r.Id == id && r.SessionId == sessionId && r.TrainingSession.OwnerId == userId);

            if (result is null) return false;

            _db.DrillResults.Remove(result);
            await _db.SaveChangesAsync();
            return true;
        }
    }
}
