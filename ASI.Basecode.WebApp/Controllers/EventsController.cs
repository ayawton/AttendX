using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Browse events (search, filters, sort), Event details and registering for an event.
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class EventsController : StudentControllerBase<EventsController>
    {
        public EventsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
        }

        /// <summary>Browse events: search, filters and the event grid.</summary>
        public IActionResult Index(string q, string status, string category, string sort)
        {
            return View(StudentService.SearchEvents(StudentId, q, status, category, sort));
        }

        /// <summary>Event details for one event.</summary>
        public IActionResult Details(int id)
        {
            var model = StudentService.GetEventDetail(StudentId, id);
            if (model == null)
            {
                Error("We could not find that event.");
                return RedirectToAction("Index");
            }
            return View(model);
        }

        /// <summary>Registers the student, or puts them on the waitlist when the event is full.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Register(int id)
        {
            try
            {
                var result = StudentService.Register(StudentId, id);
                if (result.Success) Success(result.Message); else Error(result.Message);
            }
            catch (Exception ex)
            {
                HandleExceptionLog(ex, "Register event " + id);
                Error("Something went wrong while registering. Please try again.");
            }
            return RedirectToAction("Details", new { id });
        }
    }
}
