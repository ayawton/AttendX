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
    /// Notifications screen.
    /// UI and navigation only: the screens show sample data from <see cref="StudentSampleData"/>.
    /// </summary>
    public class NotificationsController : ControllerBase<NotificationsController>
    {
        public NotificationsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>Notification list.</summary>
        public IActionResult Index()
        {
            return View(StudentSampleData.Notifications);
        }
    }
}
