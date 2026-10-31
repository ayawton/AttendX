using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Student;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    [Route("Admin")]
    public class AdminController : Controller
    {
        private readonly IEventService _eventService;

        public AdminController(IEventService eventService)
        {
            _eventService = eventService;
        }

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
            var dbEvents = _eventService.GetStudentEvents()
                .Select(e => _eventService.GetStudentEventDetail(e.Id, null))
                .Where(e => e != null && e.Id > 0)
                .ToList();

            IList<EventDetailViewModel> events = dbEvents.Count > 0 ? dbEvents : StudentSampleData.Events;
            return View("~/Views/Admin/Events.cshtml", events);
        }

        [HttpGet("Events/Details/{id?}")]
        public IActionResult EventDetails(int id = 1)
        {
            var dbDetail = _eventService.GetStudentEventDetail(id, null);
            var eventItem = (dbDetail != null && dbDetail.Id > 0)
                ? dbDetail
                : StudentSampleData.GetEvent(id);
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
