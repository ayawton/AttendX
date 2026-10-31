using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    public class AdminLogsController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Logs", "Admin");
    }
}
