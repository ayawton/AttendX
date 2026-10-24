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
    /// Student home (dashboard) screen.
    /// UI and navigation only: the screens show sample data from <see cref="StudentSampleData"/>.
    /// </summary>
    public class StudentController : ControllerBase<StudentController>
    {
        public StudentController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>Home: next event, check-in prompt and upcoming events.</summary>
        public IActionResult Index()
        {
            var model = new StudentDashboardViewModel
            {
                Student = StudentSampleData.Student,
                NextEvent = StudentSampleData.GetEvent(1),
                ConfirmedUpcoming = StudentSampleData.Registrations.Count(r => r.RegistrationStatus == "Confirmed"),
                Waitlisted = StudentSampleData.Registrations.Count(r => r.RegistrationStatus == "Waitlisted"),
                Upcoming = StudentSampleData.Events.Where(e => e.Id >= 2 && e.Id <= 4).Cast<EventCardViewModel>().ToList()
            };
            return View(model);
        }
    }
}
