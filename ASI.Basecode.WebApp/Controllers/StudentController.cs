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
    /// Student home (dashboard): the student's next event, the check-in prompt and upcoming events.
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class StudentController : StudentControllerBase<StudentController>
    {
        public StudentController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
        }

        /// <summary>Home: next event, check-in prompt and upcoming events.</summary>
        public IActionResult Index()
        {
            return View(StudentService.GetDashboard(StudentId));
        }
    }
}
