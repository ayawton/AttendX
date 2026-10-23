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
    /// Browse events and Event details screens.
    /// UI and navigation only: the screens show sample data from <see cref="StudentSampleData"/>.
    /// </summary>
    public class EventsController : ControllerBase<EventsController>
    {
        public EventsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>Browse events: search, filters and the event grid.</summary>
        public IActionResult Index()
        {
            return View(StudentSampleData.Events.Cast<EventCardViewModel>().ToList());
        }

        /// <summary>Event details for one event.</summary>
        public IActionResult Details(int id = 2)
        {
            return View(StudentSampleData.GetEvent(id));
        }
    }
}
