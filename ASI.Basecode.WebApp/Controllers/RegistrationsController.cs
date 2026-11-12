using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// My registrations, cancelling a registration, and the individual pass (QR).
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class RegistrationsController : StudentControllerBase<RegistrationsController>
    {
        public RegistrationsController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
        }

        /// <summary>My registrations list (tab: upcoming, past or all).</summary>
        public IActionResult Index(string tab)
        {
            return View(StudentService.GetRegistrations(StudentId, tab));
        }

        /// <summary>Individual pass (QR) for a confirmed registration.</summary>
        public IActionResult Pass(int id)
        {
            var model = StudentService.GetPass(StudentId, id);
            if (model == null)
            {
                Error("You need a confirmed registration to view a pass for that event.");
                return RedirectToAction("Index");
            }
            return View(model);
        }

        /// <summary>Cancels the registration (or leaves the waitlist).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Cancel(int id, string returnTo)
        {
            try
            {
                var result = StudentService.CancelRegistration(StudentId, id);
                if (result.Success) Success(result.Message); else Error(result.Message);
            }
            catch (Exception ex)
            {
                HandleExceptionLog(ex, "Cancel registration for event " + id);
                Error("Something went wrong while cancelling. Please try again.");
            }

            if (returnTo == "details")
            {
                return RedirectToAction("Details", "Events", new { id });
            }
            return RedirectToAction("Index");
        }
    }
}
