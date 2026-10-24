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
    /// Scan event QR screen.
    /// UI and navigation only: the screens show sample data from <see cref="StudentSampleData"/>.
    /// </summary>
    public class AttendanceController : ControllerBase<AttendanceController>
    {
        public AttendanceController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>Scan event QR page for the ongoing event.</summary>
        public IActionResult Scan(int id = 1)
        {
            var model = new ScanViewModel
            {
                Event = StudentSampleData.GetEvent(id),
                Student = StudentSampleData.Student
            };
            return View(model);
        }
    }
}
