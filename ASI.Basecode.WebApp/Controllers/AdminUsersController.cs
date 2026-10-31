using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    public class AdminUsersController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Users", "Admin");
    }
}
