using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [Authorize(Policy = "AdminOnly")]
    public class AdminEventsController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Events", "Admin");

        [HttpGet]
        public IActionResult Details(int id = 1) => RedirectToAction("EventDetails", "Admin", new { id });
    }
}
