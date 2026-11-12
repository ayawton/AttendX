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

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Scan event QR screen and the check-in that records the student's attendance.
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class AttendanceController : StudentControllerBase<AttendanceController>
    {
        public AttendanceController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
        }

        /// <summary>Scan event QR page for one event.</summary>
        public IActionResult Scan(int id)
        {
            var model = StudentService.GetScan(StudentId, id);
            if (model == null)
            {
                Error("We could not find that event.");
                return RedirectToAction("Index", "Registrations");
            }
            return View(model);
        }

        /// <summary>
        /// Records attendance when the scanned (or typed) code matches the event's QR code.
        /// Called with fetch() from the scan page (answers JSON); also works as a plain form post.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CheckIn(int eventId, string code)
        {
            CheckInResult result;
            try
            {
                result = StudentService.CheckIn(StudentId, eventId, code);
            }
            catch (Exception ex)
            {
                HandleExceptionLog(ex, "Check in to event " + eventId);
                result = new CheckInResult { Success = false, Code = "Error", Message = "Something went wrong while checking in. Please try again." };
            }

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = result.Success, code = result.Code, message = result.Message, status = result.AttendanceStatus, time = result.CheckedInAt });
            }

            if (result.Success) Success(result.Message); else Error(result.Message);
            return RedirectToAction("Scan", new { id = eventId });
        }
    }
}
