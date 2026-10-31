using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class RegistrationsController : ControllerBase<RegistrationsController>
    {
        private readonly IEventService _eventService;

        public RegistrationsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IEventService eventService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _eventService = eventService;
        }

        private string CurrentStudentNumber => this._session?.GetString("UserId");

        /// <summary>My registrations list.</summary>
        public IActionResult Index()
        {
            var registrations = _eventService.GetStudentRegistrations(CurrentStudentNumber);
            return View(registrations);
        }

        [HttpPost]
        public IActionResult Cancel(int id)
        {
            try
            {
                _eventService.CancelStudentRegistration(id, CurrentStudentNumber);
                TempData["SuccessMessage"] = "Your registration has been cancelled.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to cancel registration.";
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>Individual pass (QR) for a registration.</summary>
        public IActionResult Pass(int id = 0)
        {
            var student = _eventService.GetStudentProfile(CurrentStudentNumber);
            var registrations = _eventService.GetStudentRegistrations(CurrentStudentNumber);
            var registration = registrations.FirstOrDefault(r => r.EventId == id)
                               ?? registrations.FirstOrDefault();

            if (registration != null)
            {
                var detail = _eventService.GetStudentEventDetail(registration.EventId, CurrentStudentNumber);
                return View(new PassViewModel
                {
                    Event = detail,
                    Student = student,
                    RegistrationStatus = registration.RegistrationStatus,
                    AttendanceStatus = registration.AttendanceStatus
                });
            }

            var fallbackEvent = _eventService.GetStudentEventDetail(id, CurrentStudentNumber);
            return View(new PassViewModel
            {
                Event = fallbackEvent,
                Student = student,
                RegistrationStatus = "Confirmed",
                AttendanceStatus = "Not checked in"
            });
        }
    }
}
