namespace HoopLog.Services
{
    using Data;
    using Data.Models;
    using Microsoft.EntityFrameworkCore;
    using HoopLog.Services.Models;

    public class AdminUserService : IAdminUserService
    {
        public const int PageSize = 10;

        private readonly HoopLogDbContext _db;

        public AdminUserService(HoopLogDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<AdminUserViewModel>> GetUsersAsync(AdminUserQueryModel query)
        {
            var users = _db.Users.AsNoTracking();

            // Matches part of the name or the email, ignoring upper/lower case. Both sides are
            // upper-cased, so the result does not depend on the database's collation.
            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                var term = search.ToUpperInvariant();
                users = users.Where(u =>
                    u.DisplayName.ToUpper().Contains(term) ||
                    (u.NormalizedEmail != null && u.NormalizedEmail.Contains(term)));
            }

            var totalCount = await users.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            var page = Math.Clamp(query.Page, 1, totalPages);

            var items = await users
                .OrderBy(u => u.DisplayName)
                .ThenBy(u => u.Email)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(u => new AdminUserViewModel
                {
                    Id = u.Id,
                    DisplayName = u.DisplayName,
                    Email = u.Email,
                    IsAdministrator = _db.UserRoles.Any(ur => ur.UserId == u.Id &&
                        _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == RoleNames.Administrator))
                })
                .ToListAsync();

            return new PagedResult<AdminUserViewModel>(items, page, totalPages);
        }
    }
}
