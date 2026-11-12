using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Notifications screen: list, mark as read, mark all as read.
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class NotificationsController : StudentControllerBase<NotificationsController>
    {
        public NotificationsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
        }

        /// <summary>Notification list.</summary>
        public IActionResult Index()
        {
            return View(StudentService.GetNotifications(StudentId));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkRead(int id)
        {
            StudentService.MarkNotificationRead(StudentId, id);
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkAllRead()
        {
            StudentService.MarkAllNotificationsRead(StudentId);
            return RedirectToAction("Index");
        }
    }
}
