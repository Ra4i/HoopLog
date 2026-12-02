namespace HoopLog.Services
{
    using Data;
    using Data.Models;
    using Data.Models.Enums;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using HoopLog.Services.Models;

    public class AdminUserService : IAdminUserService
    {
        public const int PageSize = 10;

        private readonly HoopLogDbContext _db;
        private readonly UserManager<User> _userManager;

        public AdminUserService(HoopLogDbContext db, UserManager<User> userManager)
        {
            _db = db;
            _userManager = userManager;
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

        public async Task<RoleChangeResult> PromoteAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return RoleChangeResult.NotFound;
            if (await _userManager.IsInRoleAsync(user, RoleNames.Administrator)) return RoleChangeResult.NoChange;

            EnsureSucceeded(await _userManager.AddToRoleAsync(user, RoleNames.Administrator));
            return RoleChangeResult.Changed;
        }

        // Only the Administrator role is removed; the account keeps its User role.
        public async Task<RoleChangeResult> DemoteAsync(string userId, string requesterId)
        {
            // An administrator cannot remove their own role, so they cannot lock themselves out by mistake.
            if (userId == requesterId) return RoleChangeResult.OwnRole;

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return RoleChangeResult.NotFound;
            if (!await _userManager.IsInRoleAsync(user, RoleNames.Administrator)) return RoleChangeResult.NoChange;

            // There must always be at least one administrator left.
            var administrators = await _userManager.GetUsersInRoleAsync(RoleNames.Administrator);
            if (administrators.Count <= 1) return RoleChangeResult.LastAdministrator;

            EnsureSucceeded(await _userManager.RemoveFromRoleAsync(user, RoleNames.Administrator));
            return RoleChangeResult.Changed;
        }

        // Identity reports a failed save (for example a concurrent change) as a result, not an exception.
        private static void EnsureSucceeded(IdentityResult result)
        {
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
