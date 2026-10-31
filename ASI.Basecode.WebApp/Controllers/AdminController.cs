using ASI.Basecode.Services.ServiceModels.Student;
using Microsoft.AspNetCore.Mvc;

namespace ASI.Basecode.WebApp.Controllers
{
    [Route("Admin")]
    public class AdminController : Controller
    {
        [HttpGet("")]
        [HttpGet("Dashboard")]
        public IActionResult Dashboard()
        {
            return View("~/Views/Admin/Dashboard.cshtml");
        }

        [HttpGet("Users")]
        public IActionResult Users()
        {
            return View("~/Views/Admin/Users.cshtml");
        }

        [HttpPost("Users")]
        public IActionResult AddUser()
        {
            return RedirectToAction("Users");
        }

        [HttpGet("Organization")]
        public IActionResult Organization()
        {
            return View("~/Views/Admin/Organization.cshtml");
        }

        [HttpGet("Events")]
        public IActionResult Events()
        {
            var events = StudentSampleData.Events;
            return View("~/Views/Admin/Events.cshtml", events);
        }

        [HttpGet("Events/Details/{id?}")]
        public IActionResult EventDetails(int id = 1)
        {
            var eventItem = StudentSampleData.GetEvent(id);
            return View("~/Views/Admin/EventDetails.cshtml", eventItem);
        }

        [HttpGet("Logs")]
        [HttpGet("ActivityLogs")]
        public IActionResult Logs()
        {
            return View("~/Views/Admin/Logs.cshtml");
        }
    }
}
