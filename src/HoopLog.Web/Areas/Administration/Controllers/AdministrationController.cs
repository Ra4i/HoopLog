namespace HoopLog.Areas.Administration.Controllers
{
    using Data.Models;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    // Base class for every controller in the Administration area. Both attributes are inherited,
    // so each admin controller is routed under /Administration and needs the Administrator role:
    // anonymous visitors are sent to the login page, other users to the Access denied page.
    [Area(AreaName)]
    [Authorize(Roles = RoleNames.Administrator)]
    public abstract class AdministrationController : Controller
    {
        public const string AreaName = "Administration";
    }
}
