using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Security.Claims;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Reports &amp; Records.
    /// The System Admin sees every organization's events (admin layout).
    /// Organization accounts and active organization staff see only their own organization's events (organizer layout).
    /// Everyone else is sent back to the login page.
    /// </summary>
    [AllowAnonymous] // Same as OrganizerController: access is checked by ReportService.ResolveScope in every action.
    public class ReportsController : Controller
    {
        private const string AdminLayout = "_AdminLayout";
        private const string OrganizerLayout = "_OrganizerLayout";

        private readonly IReportService _reports;

        public ReportsController(IReportService reports)
        {
            _reports = reports;
        }

        // ------------------------------------------------------------------ pages

        /// <summary>/Reports opens the first report.</summary>
        public IActionResult Index()
        {
            return RedirectToAction(nameof(Registration));
        }

        /// <summary>/Reports/Registration?eventId=1&amp;status=Confirmed&amp;q=lentejas</summary>
        [HttpGet]
        public IActionResult Registration(int? eventId, string status, string q)
        {
            var scope = CurrentScope();
            if (!scope.IsAllowed)
            {
                return Denied();
            }

            var model = _reports.GetRegistrationReport(scope, eventId, status, q);
            UseLayoutFor(scope);
            return View(model);
        }

        /// <summary>/Reports/Attendance?eventId=1&amp;outcome=Late&amp;q=lentejas</summary>
        [HttpGet]
        public IActionResult Attendance(int? eventId, string outcome, string q)
        {
            var scope = CurrentScope();
            if (!scope.IsAllowed)
            {
                return Denied();
            }

            var model = _reports.GetAttendanceReport(scope, eventId, outcome, q);
            UseLayoutFor(scope);
            return View(model);
        }

        /// <summary>/Reports/Absent?eventId=1&amp;q=lentejas</summary>
        [HttpGet]
        public IActionResult Absent(int? eventId, string q)
        {
            var scope = CurrentScope();
            if (!scope.IsAllowed)
            {
                return Denied();
            }

            var model = _reports.GetAbsentReport(scope, eventId, q);
            UseLayoutFor(scope);
            return View(model);
        }

        // ------------------------------------------------------------------ who is signed in

        /// <summary>The login ID (Student ID or ORG-... ID), read the same way OrganizerController reads it.</summary>
        private string CurrentLoginId
        {
            get
            {
                var sessionId = HttpContext.Session?.GetString("UserId");
                if (!string.IsNullOrWhiteSpace(sessionId))
                {
                    return sessionId;
                }
                return User?.FindFirst("UserId")?.Value
                    ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            }
        }

        private bool IsSystemAdmin
        {
            get
            {
                return User?.IsInRole("Admin") == true
                    || string.Equals(HttpContext.Session?.GetString("UserRole"), "Admin", StringComparison.OrdinalIgnoreCase);
            }
        }

        private ReportScope CurrentScope()
        {
            return _reports.ResolveScope(CurrentLoginId, IsSystemAdmin);
        }

        /// <summary>The views read these to pick the admin or organizer sidebar.</summary>
        private void UseLayoutFor(ReportScope scope)
        {
            ViewData["ReportsLayout"] = scope.IsSystemWide ? AdminLayout : OrganizerLayout;
            ViewData["ReportsScopeName"] = scope.OrganizationName;
        }

        private IActionResult Denied()
        {
            TempData["ErrorMessage"] = "Reports are only available to administrators and organization staff.";
            return RedirectToAction("Login", "Account");
        }
    }
}
