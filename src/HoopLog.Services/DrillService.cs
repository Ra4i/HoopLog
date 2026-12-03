namespace HoopLog.Services
{
    using Data;
    using Data.Models;
    using Data.Models.Enums;
    using Microsoft.EntityFrameworkCore;
    using HoopLog.Services.Models;

    public class DrillService : IDrillService
    {
        public const int PageSize = 10;

        private readonly HoopLogDbContext _db;

        public DrillService(HoopLogDbContext db)
        {
            _db = db;
        }

        public async Task<IEnumerable<Drill>> GetAvailableDrillsAsync(string userId)
        {
            return await _db.Drills
                .AsNoTracking()
                .Include(d => d.Team)
                .Where(d => !d.IsArchived &&
                            d.Team.Memberships.Any(m => m.UserId == userId))
                .OrderBy(d => d.Name)
                .ThenBy(d => d.Team.Name)
                .ToListAsync();
        }

        public async Task<Drill?> GetAvailableByIdAsync(int id, string userId)
        {
            return await _db.Drills
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == id && !d.IsArchived &&
                    d.Team.Memberships.Any(m => m.UserId == userId));
        }

        public async Task<PagedResult<Drill>> GetManagedDrillsAsync(string userId, DrillQueryModel query)
        {
            var drills = _db.Drills
                .AsNoTracking()
                .Where(d => !d.IsArchived &&
                            d.Team.Memberships.Any(m => m.UserId == userId && m.Role == TeamRole.Coach));

            // Matches part of the drill name or description, ignoring upper/lower case. Both sides are
            // upper-cased, so the result does not depend on the database's collation.
            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                var term = search.ToUpperInvariant();
                drills = drills.Where(d =>
                    d.Name.ToUpper().Contains(term) ||
                    d.Description.ToUpper().Contains(term));
            }

            var totalCount = await drills.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            var page = Math.Clamp(query.Page, 1, totalPages);

            // The team id keeps two teams with the same name apart, and the drill id gives drills with
            // the same name a fixed order, so no drill is shown on two pages or skipped.
            var items = await drills
                .Include(d => d.Team)
                .OrderBy(d => d.Team.Name)
                .ThenBy(d => d.TeamId)
                .ThenBy(d => d.Name)
                .ThenBy(d => d.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return new PagedResult<Drill>(items, page, totalPages);
        }

        public async Task<IEnumerable<Team>> GetCoachedTeamsAsync(string userId)
        {
            return await _db.Teams
                .AsNoTracking()
                .Where(t => t.Memberships.Any(m => m.UserId == userId && m.Role == TeamRole.Coach))
                .OrderBy(t => t.Name)
                .ToListAsync();
        }

        public async Task<Drill?> GetManagedByIdAsync(int id, string userId)
        {
            return await _db.Drills
                .AsNoTracking()
                .Include(d => d.Team)
                .FirstOrDefaultAsync(d => d.Id == id && !d.IsArchived &&
                    d.Team.Memberships.Any(m => m.UserId == userId && m.Role == TeamRole.Coach));
        }

        public async Task<bool> CreateAsync(Drill drill, int teamId, string userId)
        {
            var coachedTeamId = await _db.Teams
                .Where(t => t.Id == teamId && t.Memberships.Any(m =>
                    m.UserId == userId && m.Role == TeamRole.Coach))
                .Select(t => (int?)t.Id)
                .FirstOrDefaultAsync();
            if (coachedTeamId is null) return false;

            drill.TeamId = coachedTeamId.Value;
            drill.IsArchived = false;
            _db.Drills.Add(drill);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<DrillUpdateResult> UpdateAsync(Drill updatedDrill, string userId)
        {
            var drill = await _db.Drills.FirstOrDefaultAsync(d => d.Id == updatedDrill.Id &&
                !d.IsArchived &&
                d.Team.Memberships.Any(m => m.UserId == userId && m.Role == TeamRole.Coach));
            if (drill is null) return DrillUpdateResult.NotFound;

            // Existing results are stored in the shape of the current metric type.
            if (drill.MetricType != updatedDrill.MetricType &&
                await _db.DrillResults.AnyAsync(r => r.DrillId == drill.Id))
            {
                return DrillUpdateResult.MetricTypeLocked;
            }

            drill.Name = updatedDrill.Name;
            drill.Category = updatedDrill.Category;
            drill.Description = updatedDrill.Description;
            drill.MetricType = updatedDrill.MetricType;
            await _db.SaveChangesAsync();
            return DrillUpdateResult.Updated;
        }

        public async Task<bool> ArchiveAsync(int id, string userId)
        {
            var drill = await _db.Drills.FirstOrDefaultAsync(d => d.Id == id &&
                !d.IsArchived &&
                d.Team.Memberships.Any(m => m.UserId == userId && m.Role == TeamRole.Coach));
            if (drill is null) return false;

            drill.IsArchived = true;
            await _db.SaveChangesAsync();
            return true;
        }
    }
}
