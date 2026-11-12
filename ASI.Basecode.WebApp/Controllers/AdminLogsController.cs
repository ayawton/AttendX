using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [Authorize(Policy = "AdminOnly")]
    public class AdminLogsController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Logs", "Admin");
    }
}
