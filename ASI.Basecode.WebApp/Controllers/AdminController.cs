using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Admin;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// System Administration. Every page and action here is restricted to accounts whose role is Admin.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [Route("Admin")]
    public class AdminController : Controller
    {
        private readonly IEventService _eventService;
        private readonly IAdminService _adminService;
        private readonly IPasswordResetService _passwordReset;

        public AdminController(IEventService eventService, IAdminService adminService, IPasswordResetService passwordReset)
        {
            _eventService = eventService;
            _adminService = adminService;
            _passwordReset = passwordReset;
        }

        /// <summary>users.id of the signed-in administrator (the DbId claim written at sign-in).</summary>
        private int CurrentAdminId
        {
            get
            {
                var value = User.FindFirst("DbId")?.Value;
                return int.TryParse(value, out var id) ? id : 0;
            }
        }

        // ----------------------------------------------------------- Dashboard

        [HttpGet("")]
        [HttpGet("Dashboard")]
        public IActionResult Dashboard()
        {
            return View("~/Views/Admin/Dashboard.cshtml", _adminService.GetDashboard());
        }

        // --------------------------------------------------------------- Users

        [HttpGet("Users")]
        public IActionResult Users(string q, string role, string status, int page = 1)
        {
            return View("~/Views/Admin/Users.cshtml", _adminService.GetUsersPage(q, role, status, CurrentAdminId, page));
        }

        [HttpPost("Users/Create")]
        [ValidateAntiForgeryToken]
        public IActionResult CreateUser(AdminUserFormModel model)
        {
            var result = _adminService.CreateUser(model, CurrentAdminId);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Users));
            }

            // Show the same page again with what was typed, so nothing has to be re-entered.
            var page = _adminService.GetUsersPage(null, null, null, CurrentAdminId);
            ViewBag.ErrorMessage = result.Message;
            ViewBag.ReopenForm = "add";
            ViewBag.Form = model;
            return View("~/Views/Admin/Users.cshtml", page);
        }

        [HttpPost("Users/Update")]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateUser(AdminUserFormModel model)
        {
            var result = _adminService.UpdateUser(model, CurrentAdminId);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Users));
            }

            var page = _adminService.GetUsersPage(null, null, null, CurrentAdminId);
            ViewBag.ErrorMessage = result.Message;
            ViewBag.ReopenForm = "edit";
            ViewBag.Form = model;
            return View("~/Views/Admin/Users.cshtml", page);
        }

        [HttpPost("Users/Status")]
        [ValidateAntiForgeryToken]
        public IActionResult SetUserStatus(int id, bool active)
        {
            var result = _adminService.SetUserStatus(id, active, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Users));
        }

        [HttpPost("Users/Delete")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteUser(int id)
        {
            var result = _adminService.DeleteUser(id, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Users));
        }

        // -------------------------------------------------------- Organization

        [HttpGet("Organization")]
        public IActionResult Organization(string q, string status, string program)
        {
            return View("~/Views/Admin/Organization.cshtml", _adminService.GetOrganizationsPage(q, status, program));
        }

        [HttpPost("Organization/Update")]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateOrganization(AdminOrganizationFormModel model)
        {
            var result = _adminService.UpdateOrganization(model, CurrentAdminId);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Organization));
            }

            var page = _adminService.GetOrganizationsPage(null, null, null);
            ViewBag.ErrorMessage = result.Message;
            ViewBag.ReopenForm = "edit";
            ViewBag.Form = model;
            return View("~/Views/Admin/Organization.cshtml", page);
        }

        [HttpPost("Organization/Status")]
        [ValidateAntiForgeryToken]
        public IActionResult SetOrganizationStatus(int id, bool active)
        {
            var result = _adminService.SetOrganizationStatus(id, active, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Organization));
        }

        [HttpPost("Organization/Approve")]
        [ValidateAntiForgeryToken]
        public IActionResult ApproveOrganization(int id)
        {
            var result = _adminService.ApproveOrganization(id, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Organization));
        }

        [HttpPost("Organization/Reject")]
        [ValidateAntiForgeryToken]
        public IActionResult RejectOrganization(int id)
        {
            var result = _adminService.RejectOrganization(id, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Organization));
        }

        // ------------------------------------------------------ password resets

        [HttpGet("PasswordRequests")]
        public IActionResult PasswordRequests(string q, string status)
        {
            return View("~/Views/Admin/PasswordRequests.cshtml", _passwordReset.GetRequestsPage(q, status));
        }

        [HttpPost("PasswordRequests/Approve")]
        [ValidateAntiForgeryToken]
        public IActionResult ApprovePasswordReset(int id)
        {
            var result = _passwordReset.Approve(id, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(PasswordRequests));
        }

        [HttpPost("PasswordRequests/Reject")]
        [ValidateAntiForgeryToken]
        public IActionResult RejectPasswordReset(int id, string reason)
        {
            var result = _passwordReset.Reject(id, reason, CurrentAdminId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(PasswordRequests));
        }

        // -------------------------------------------------------------- Events

        [HttpGet("Events")]
        public IActionResult Events(string q, string status, string category, string sort, int page = 1)
        {
            return View("~/Views/Admin/Events.cshtml", _adminService.GetEventsPage(q, status, category, sort, page));
        }

        [HttpGet("Events/Details/{id?}")]
        public IActionResult EventDetails(int id = 1)
        {
            var dbDetail = _eventService.GetStudentEventDetail(id, null);
            var eventItem = (dbDetail != null && dbDetail.Id > 0)
                ? dbDetail
                : StudentSampleData.GetEvent(id);
            return View("~/Views/Admin/EventDetails.cshtml", eventItem);
        }

        // ----------------------------------------------------------- Activity log

        [HttpGet("Logs")]
        [HttpGet("ActivityLogs")]
        public IActionResult Logs(string q, string module, DateTime? from, DateTime? to, int page = 1)
        {
            return View("~/Views/Admin/Logs.cshtml", _adminService.GetLogsPage(q, module, from, to, page));
        }

        [HttpGet("Logs/Export")]
        public IActionResult ExportLogs(string q, string module, DateTime? from, DateTime? to)
        {
            var csv = new StringBuilder();
            csv.AppendLine("When,Module,Action,Performed by,Details");

            // Export every page that matches the current filters, not just the visible 50 rows.
            const int exportPageSize = 5000;
            var pageNumber = 1;
            AdminLogsPageViewModel page;
            do
            {
                page = _adminService.GetLogsPage(q, module, from, to, pageNumber, exportPageSize);
                foreach (var item in page.Items)
                {
                    csv.AppendLine(string.Join(",",
                        Csv(item.When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        Csv(item.Module),
                        Csv(item.Action),
                        Csv(item.ActorName),
                        Csv(item.Details)));
                }
                pageNumber++;
            }
            while (pageNumber <= page.TotalPages);

            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return File(bytes, "text/csv", $"attendx-activity-log-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        }

        private static string Csv(string value)
        {
            var text = value ?? string.Empty;
            // Stop spreadsheet programs from running text that starts like a formula.
            if (text.Length > 0 && "=+-@".IndexOf(text[0]) >= 0) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
    }
}
