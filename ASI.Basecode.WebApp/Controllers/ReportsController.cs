using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Reports;
using ASI.Basecode.Services.Services;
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

        // ------------------------------------------------------------------ report pages

        /// <summary>/Reports opens the first report.</summary>
        public IActionResult Index()
        {
            return RedirectToAction(nameof(Registration));
        }

        [HttpGet]
        public IActionResult Registration(int? eventId, string status, string q)
        {
            return ShowReport(scope => _reports.GetRegistrationReport(scope, eventId, status, q));
        }

        [HttpGet]
        public IActionResult Attendance(int? eventId, string outcome, string q)
        {
            return ShowReport(scope => _reports.GetAttendanceReport(scope, eventId, outcome, q));
        }

        [HttpGet]
        public IActionResult Absent(int? eventId, string q)
        {
            return ShowReport(scope => _reports.GetAbsentReport(scope, eventId, q));
        }

        /// <summary>/Reports/Percentage?view=students&amp;sort=lowest</summary>
        [HttpGet]
        public IActionResult Percentage(string view, string q, string sort)
        {
            return ShowReport(scope => _reports.GetPercentageReport(scope, view, q, sort));
        }

        [HttpGet]
        public IActionResult Summary(int? eventId)
        {
            return ShowReport(scope => _reports.GetEventSummary(scope, eventId));
        }

        /// <summary>/Reports/Sheet?eventId=1&amp;mode=signin (blank sheet) or mode=record (who attended)</summary>
        [HttpGet]
        public IActionResult Sheet(int? eventId, string mode)
        {
            return ShowReport(scope => _reports.GetAttendanceSheet(scope, eventId, mode));
        }

        [HttpGet]
        public IActionResult Export(int? eventId)
        {
            return ShowReport(scope => _reports.GetExportPage(scope, eventId));
        }

        // ------------------------------------------------------------------ CSV downloads

        [HttpGet]
        public IActionResult ExportRegistrations(int? eventId, string status, string q)
        {
            return Csv(scope => ReportCsv.Registrations(_reports.GetRegistrationReport(scope, eventId, status, q)), eventId);
        }

        [HttpGet]
        public IActionResult ExportAttendance(int? eventId, string outcome, string q)
        {
            return Csv(scope => ReportCsv.Attendance(_reports.GetAttendanceReport(scope, eventId, outcome, q)), eventId);
        }

        [HttpGet]
        public IActionResult ExportAbsent(int? eventId, string q)
        {
            return Csv(scope => ReportCsv.Absent(_reports.GetAbsentReport(scope, eventId, q)), eventId);
        }

        [HttpGet]
        public IActionResult ExportEventRates(string q, string sort)
        {
            return Csv(scope => ReportCsv.EventRates(_reports.GetPercentageReport(scope, "events", q, sort)), null);
        }

        [HttpGet]
        public IActionResult ExportStudentRates(string q, string sort)
        {
            return Csv(scope => ReportCsv.StudentRates(_reports.GetPercentageReport(scope, "students", q, sort)), null);
        }

        // ------------------------------------------------------------------ shared plumbing

        /// <summary>Checks access, builds the model and shows the view named after the action.</summary>
        private IActionResult ShowReport(Func<ReportScope, object> build)
        {
            var scope = CurrentScope();
            if (!scope.IsAllowed)
            {
                return Denied();
            }

            var model = build(scope);
            ViewData["ReportsLayout"] = scope.IsSystemWide ? AdminLayout : OrganizerLayout;
            ViewData["ReportsScopeName"] = scope.OrganizationName;
            return View(model);
        }

        /// <summary>Checks access and sends a CSV file, or goes back to the Export page if there is nothing to export.</summary>
        private IActionResult Csv(Func<ReportScope, ReportCsvFile> build, int? eventId)
        {
            var scope = CurrentScope();
            if (!scope.IsAllowed)
            {
                return Denied();
            }

            var file = build(scope);
            if (file == null)
            {
                return RedirectToAction(nameof(Export), new { eventId });
            }
            return File(file.Content, "text/csv", file.FileName);
        }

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

        private IActionResult Denied()
        {
            TempData["ErrorMessage"] = "Reports are only available to administrators and organization staff.";
            return RedirectToAction("Login", "Account");
        }
    }
}
