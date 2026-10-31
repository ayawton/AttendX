using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class EventsController : ControllerBase<EventsController>
    {
        private readonly IEventService _eventService;

        public EventsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IEventService eventService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _eventService = eventService;
        }

        private string CurrentStudentNumber => this._session?.GetString("UserId");

        /// <summary>Browse events: search, filters and the event grid.</summary>
        public IActionResult Index(string search = null, string status = "All", string category = "All events", string sort = "soonest")
        {
            var events = _eventService.GetStudentEvents(search, status, category, sort);
            ViewBag.SearchQuery = search;
            ViewBag.StatusFilter = string.IsNullOrWhiteSpace(status) ? "All" : status;
            ViewBag.CategoryFilter = string.IsNullOrWhiteSpace(category) ? "All events" : category;
            ViewBag.SortOrder = string.IsNullOrWhiteSpace(sort) ? "soonest" : sort;
            return View(events);
        }

        /// <summary>Event details for one event.</summary>
        public IActionResult Details(int id = 0)
        {
            var model = _eventService.GetStudentEventDetail(id, CurrentStudentNumber);
            return View(model);
        }

        /// <summary>Register the currently signed-in student for an event while enforcing event capacity.</summary>
        [HttpPost]
        public IActionResult Register(int id)
        {
            try
            {
                var status = _eventService.RegisterStudentForEvent(id, CurrentStudentNumber);
                TempData["SuccessMessage"] = status == "Waitlisted"
                    ? "The event is at capacity, so you have been added to the waitlist."
                    : "You have been registered for this event! Your digital pass is now ready.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while registering for the event.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
