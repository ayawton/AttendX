using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [Authorize(Policy = "AdminOnly")]
    public class AdminOrganizationController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Organization", "Admin");
    }
}
