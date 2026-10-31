using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class AdminLogsController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Logs", "Admin");
    }
}
