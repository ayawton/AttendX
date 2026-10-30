using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    public class AdminDashboardController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Dashboard", "Admin");
    }
}
