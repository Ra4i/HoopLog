namespace HoopLog.Areas.Administration.Controllers
{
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

        public async Task<IActionResult> Index(AdminUserQueryModel query)
        {
            // A search that is too long is reported on the form and left out of the search.
            var applied = ModelState.IsValid ? query : new AdminUserQueryModel { Page = query.Page };

            return View(new UserListViewModel
            {
                Query = query,
                Users = await _adminUserService.GetUsersAsync(applied)
            });
        }
    }
}
