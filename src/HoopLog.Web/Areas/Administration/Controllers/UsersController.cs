namespace HoopLog.Areas.Administration.Controllers
{
    using System.Security.Claims;
    using Data.Models.Enums;
    using Microsoft.AspNetCore.Mvc;
    using Models;
    using Services;
    using Services.Models;

    public class UsersController : AdministrationController
    {
        private readonly IAdminUserService _adminUserService;

        public UsersController(IAdminUserService adminUserService)
        {
            _adminUserService = adminUserService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        public async Task<IActionResult> Index(AdminUserQueryModel query)
        {
            // A search that is too long is reported on the form and left out of the search.
            var applied = ModelState.IsValid ? query : new AdminUserQueryModel { Page = query.Page };

            return View(new UserListViewModel
            {
                Query = query,
                Users = await _adminUserService.GetUsersAsync(applied),
                CurrentUserId = UserId
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Promote(string id, AdminUserQueryModel query)
        {
            var result = await _adminUserService.PromoteAsync(id);
            return AfterRoleChange(result, "The user is now an administrator.", query);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Demote(string id, AdminUserQueryModel query)
        {
            var result = await _adminUserService.DemoteAsync(id, UserId);
            return AfterRoleChange(result, "The user is no longer an administrator.", query);
        }

        // Back to the same search and page of the list, with a message about what happened.
        private IActionResult AfterRoleChange(RoleChangeResult result, string changedMessage, AdminUserQueryModel query)
        {
            if (result == RoleChangeResult.NotFound) return NotFound();

            if (result is RoleChangeResult.Changed or RoleChangeResult.NoChange)
            {
                TempData["Message"] = result == RoleChangeResult.Changed ? changedMessage : "Nothing changed.";
            }
            else
            {
                TempData["Error"] = result == RoleChangeResult.OwnRole
                    ? "You cannot remove your own Administrator role."
                    : "The last administrator cannot be demoted.";
            }

            return RedirectToAction(nameof(Index), new { query.Search, query.Page });
        }
    }
}
