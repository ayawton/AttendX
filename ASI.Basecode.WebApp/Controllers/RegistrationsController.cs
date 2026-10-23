using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Linq;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// My registrations and Individual pass screens.
    /// UI and navigation only: the screens show sample data from <see cref="StudentSampleData"/>.
    /// </summary>
    public class RegistrationsController : ControllerBase<RegistrationsController>
    {
        public RegistrationsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>My registrations list.</summary>
        public IActionResult Index()
        {
            return View(StudentSampleData.Registrations);
        }

        /// <summary>Individual pass (QR) for a registration.</summary>
        public IActionResult Pass(int id = 1)
        {
            var registration = StudentSampleData.Registrations.FirstOrDefault(r => r.EventId == id)
                               ?? StudentSampleData.Registrations.First();
            var model = new PassViewModel
            {
                Event = registration.Event,
                Student = StudentSampleData.Student,
                RegistrationStatus = registration.RegistrationStatus,
                AttendanceStatus = registration.AttendanceStatus
            };
            return View(model);
        }
    }
}
