namespace HoopLog.Services
{
    using Data;
    using Data.Models.Enums;
    using Microsoft.EntityFrameworkCore;
    using HoopLog.Services.Models;

    // Read-only overview of every team for administrators.
    public class AdminTeamService : IAdminTeamService
    {
        public const int PageSize = 10;

        private readonly HoopLogDbContext _db;

        public AdminTeamService(HoopLogDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<AdminTeamViewModel>> GetTeamsAsync(int page)
        {
            var totalCount = await _db.Teams.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            // Team names are not unique, so the id keeps the order the same on every page.
            var items = await _db.Teams
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .ThenBy(t => t.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(t => new AdminTeamViewModel
                {
                    Id = t.Id,
                    Name = t.Name,
                    CreatedAt = t.CreatedAt,
                    CoachCount = t.Memberships.Count(m => m.Role == TeamRole.Coach),
                    PlayerCount = t.Memberships.Count(m => m.Role == TeamRole.Player)
                })
                .ToListAsync();

            return new PagedResult<AdminTeamViewModel>(items, page, totalPages);
        }
    }
}
