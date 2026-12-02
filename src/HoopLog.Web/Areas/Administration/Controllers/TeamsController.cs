namespace HoopLog.Areas.Administration.Controllers
{
    using Microsoft.AspNetCore.Mvc;
    using Services;

    // Read-only team overview. The main app also has a TeamsController; the [Area] attribute
    // inherited from AdministrationController keeps the two apart (/Administration/Teams vs /Teams).
    public class TeamsController : AdministrationController
    {
        private readonly IAdminTeamService _adminTeamService;

        public TeamsController(IAdminTeamService adminTeamService)
        {
            _adminTeamService = adminTeamService;
        }

        public async Task<IActionResult> Index(int page = 1)
        {
            return View(await _adminTeamService.GetTeamsAsync(page));
        }
    }
}
