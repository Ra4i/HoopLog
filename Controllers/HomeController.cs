namespace HoopLog.Controllers
{
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        // Error pages are re-executed with the original HTTP method, so POST requests must
        // reach this action without an antiforgery check.
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error(int? id)
        {
            var statusCode = id is >= 400 and <= 599 ? id.Value : StatusCodes.Status500InternalServerError;
            Response.StatusCode = statusCode;

            return statusCode switch
            {
                StatusCodes.Status400BadRequest => View("BadRequest"),
                StatusCodes.Status404NotFound => View("NotFound"),
                StatusCodes.Status500InternalServerError => View("ServerError"),
                _ => View()
            };
        }
    }
}
