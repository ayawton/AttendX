using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Linq;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class StudentController : ControllerBase<StudentController>
    {
        private readonly IEventService _eventService;

        public StudentController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IEventService eventService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _eventService = eventService;
        }

        private string CurrentStudentNumber => this._session?.GetString("UserId");

        /// <summary>Home: next event, check-in prompt and upcoming events.</summary>
        public IActionResult Index()
        {
            var student = _eventService.GetStudentProfile(CurrentStudentNumber);
            var registrations = _eventService.GetStudentRegistrations(CurrentStudentNumber);
            var allEvents = _eventService.GetStudentEvents();

            var nextEventCard = registrations.FirstOrDefault(r => r.RegistrationStatus == "Confirmed")?.Event
                                ?? registrations.FirstOrDefault()?.Event
                                ?? allEvents.FirstOrDefault();

            var nextEventDetail = nextEventCard != null
                ? _eventService.GetStudentEventDetail(nextEventCard.Id, CurrentStudentNumber)
                : _eventService.GetStudentEventDetail(0, CurrentStudentNumber);

            var model = new StudentDashboardViewModel
            {
                Student = student,
                NextEvent = nextEventDetail,
                ConfirmedUpcoming = registrations.Count(r => r.RegistrationStatus == "Confirmed"),
                Waitlisted = registrations.Count(r => r.RegistrationStatus == "Waitlisted"),
                Upcoming = allEvents.Take(6).ToList()
            };
            return View(model);
        }
    }
}
