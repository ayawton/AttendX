using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class AttendanceController : ControllerBase<AttendanceController>
    {
        private readonly IEventService _eventService;

        public AttendanceController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IEventService eventService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _eventService = eventService;
        }

        private string CurrentStudentNumber => this._session?.GetString("UserId");

        /// <summary>Scan event QR page for the ongoing event.</summary>
        public IActionResult Scan(int id = 0)
        {
            var model = new ScanViewModel
            {
                Event = _eventService.GetStudentEventDetail(id, CurrentStudentNumber),
                Student = _eventService.GetStudentProfile(CurrentStudentNumber)
            };
            return View(model);
        }
    }
}
