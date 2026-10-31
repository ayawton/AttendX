using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class AdminUsersController : Controller
    {
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Users", "Admin");
    }
}
