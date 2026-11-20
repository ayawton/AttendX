using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using System.Security.Claims;

namespace ASI.Basecode.WebApp.Controllers
{
    [Authorize(Policy = "OrganizerWorkspace")]
    public class OrganizerController : ControllerBase<OrganizerController>
    {
        private const long MaxAvatarBytes = 2 * 1024 * 1024;
        private const long MaxImageBytes = 5 * 1024 * 1024;
        private const string AvatarFolder = "uploads/avatars";

        private readonly IUserService _userService;
        private readonly IEventService _eventService;
        private readonly IOrganizationStaffService _staffService;
        private readonly IStudentService _studentService;
        private readonly ISecurityQuestionService _securityQuestions;
        private readonly IWebHostEnvironment _env;

        public OrganizerController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IUserService userService,
                              IEventService eventService,
                              IOrganizationStaffService staffService,
                              IStudentService studentService,
                              ISecurityQuestionService securityQuestions,
                              IWebHostEnvironment env,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _userService = userService;
            _eventService = eventService;
            _staffService = staffService;
            _studentService = studentService;
            _securityQuestions = securityQuestions;
            _env = env;
        }

        private string CurrentLoginId
        {
            get
            {
                var sessionId = this._session?.GetString("UserId");
                if (!string.IsNullOrWhiteSpace(sessionId))
                {
                    return sessionId;
                }
                return User?.FindFirst("UserId")?.Value
                    ?? User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            }
        }

        private string CurrentOrgName => this._session?.GetString("OrganizationName");

        private void SyncOrganizationSession()
        {
            if (this._session == null)
            {
                return;
            }

            var profile = _userService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            if (profile != null && profile.Id > 0)
            {
                this._session.SetString("OrganizationName", profile.Name ?? string.Empty);
                this._session.SetString("OrganizationLogoUrl", profile.LogoUrl ?? string.Empty);
            }
        }

        /// <summary>
        /// The signed-in account no longer maps to an active organization (removed staff, deactivated org).
        /// End the session instead of falling back to another organization's data.
        /// </summary>
        private IActionResult NoOrganizationAccess()
        {
            TempData["ErrorMessage"] = "No active organization is linked to your account. Please sign in again.";
            return RedirectToAction("SignOutUser", "Account");
        }

        public IActionResult Index(int? id = null)
        {
            SyncOrganizationSession();
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            if (currentEvent == null)
            {
                return NoOrganizationAccess();
            }

            var organizerSummary = _eventService.GetOrganizerSummary(CurrentLoginId, CurrentOrgName);

            var model = new OrganizerDashboardViewModel
            {
                Organizer = organizerSummary,
                CurrentEvent = currentEvent,
                Events = events,
                LatestCheckIns = currentEvent.Id > 0
                    ? _eventService.GetLatestCheckIns(currentEvent.Id)
                    : new System.Collections.Generic.List<CheckInItemViewModel>()
            };
            return View(model);
        }

        public IActionResult ScanPass(int? id = null)
        {
            this._session.SetString("OrganizerEventOpsNav", "events");
            ViewData["ActiveNav"] = "events";
            var model = _eventService.GetScanPassPage(id, CurrentLoginId, CurrentOrgName);
            if (model == null || model.CurrentEvent == null || model.CurrentEvent.Id == 0)
            {
                TempData["ErrorMessage"] = "Create an event first so you can scan student passes.";
                return RedirectToAction(nameof(CreateEvent));
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CheckInPass(int eventId, string code)
        {
            try
            {
                var result = _eventService.CheckInPass(eventId, code, CurrentLoginId, CurrentOrgName);
                return Json(new
                {
                    success = result.Success,
                    code = result.Code,
                    message = result.Message,
                    studentName = result.StudentName,
                    studentNumber = result.StudentNumber,
                    program = result.Program,
                    registrationStatus = result.RegistrationStatus,
                    attendanceStatus = result.AttendanceStatus,
                    time = result.CheckInTime
                });
            }
            catch (Exception ex)
            {
                HandleExceptionLog(ex, "Organizer pass check-in for event " + eventId);
                return Json(new
                {
                    success = false,
                    code = "Error",
                    message = "Something went wrong while checking in. Please try again."
                });
            }
        }

        public IActionResult Participants(int? id = null, string search = null, string status = "All", string attendance = "All", string tab = "participants")
        {
            this._session.SetString("OrganizerEventOpsNav", "participants");
            ViewData["ActiveNav"] = "participants";
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            if (currentEvent == null)
            {
                return NoOrganizationAccess();
            }

            var participants = _eventService.GetEventParticipants(currentEvent.Id, CurrentLoginId, CurrentOrgName, search, status, attendance);
            var candidateStudents = _eventService.GetWalkInCandidateStudents();
            var attendanceHistory = _eventService.GetOrganizationAttendanceHistory(currentEvent.Id > 0 ? (int?)currentEvent.Id : null, CurrentLoginId, CurrentOrgName, search);

            var model = new OrganizerParticipantsViewModel
            {
                CurrentEvent = currentEvent,
                Events = events,
                Participants = participants,
                CandidateStudents = candidateStudents,
                AttendanceHistory = attendanceHistory,
                SearchQuery = search,
                StatusFilter = string.IsNullOrWhiteSpace(status) ? "All" : status,
                AttendanceFilter = string.IsNullOrWhiteSpace(attendance) ? "All" : attendance,
                ActiveTab = string.Equals(tab, "history", StringComparison.OrdinalIgnoreCase) ? "history" : "participants"
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ManualRegisterParticipant(int eventId, string studentNumber)
        {
            try
            {
                _eventService.RegisterWalkInStudent(eventId, studentNumber, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = $"Student '{studentNumber}' has been manually registered for the event.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to register participant.";
            }

            return RedirectToAction(nameof(Participants), new { id = eventId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelParticipantRegistration(int eventId, int registrationId, string cancellationReason)
        {
            try
            {
                _eventService.CancelParticipantRegistrationByOrganizer(registrationId, cancellationReason, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = "Participant registration has been cancelled and the student has been notified.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that participant record.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to cancel participant registration.";
            }

            return RedirectToAction(nameof(Participants), new { id = eventId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RecordParticipantAttendance(int eventId, int registrationId, string attendanceStatus, string notes, string reason)
        {
            try
            {
                _eventService.RecordManualAttendance(registrationId, attendanceStatus, notes, reason, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = $"Attendance status updated to '{attendanceStatus}'.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that participant record.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to update participant attendance.";
            }

            return RedirectToAction(nameof(Participants), new { id = eventId });
        }

        public IActionResult RegisterWalkIn(int? id = null, string search = null, string from = null)
        {
            if (string.Equals(from, "participants", StringComparison.OrdinalIgnoreCase) || string.Equals(from, "events", StringComparison.OrdinalIgnoreCase))
            {
                this._session.SetString("OrganizerEventOpsNav", from.ToLowerInvariant());
            }
            var walkInNav = this._session.GetString("OrganizerEventOpsNav");
            ViewData["ActiveNav"] = (walkInNav == "participants" || walkInNav == "events") ? walkInNav : "events";
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            if (currentEvent == null)
            {
                return NoOrganizationAccess();
            }

            var students = _eventService.GetWalkInCandidateStudents(search);

            var model = new OrganizerWalkInViewModel
            {
                CurrentEvent = currentEvent,
                Events = events,
                Students = students,
                TotalRecords = students.Count,
                CurrentPage = 1,
                TotalPages = 1
            };
            ViewBag.SearchQuery = search;
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RegisterWalkInStudent(int eventId, string studentNumber)
        {
            try
            {
                _eventService.RegisterWalkInStudent(eventId, studentNumber, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = $"Student '{studentNumber}' has been registered for the event.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to register walk-in student.";
            }

            return RedirectToAction(nameof(RegisterWalkIn), new { id = eventId });
        }

        public IActionResult EventDashboard(int? id = null, string from = null)
        {
            if (string.Equals(from, "participants", StringComparison.OrdinalIgnoreCase) || string.Equals(from, "events", StringComparison.OrdinalIgnoreCase))
            {
                this._session.SetString("OrganizerEventOpsNav", from.ToLowerInvariant());
            }
            var activeNav = this._session.GetString("OrganizerEventOpsNav");
            ViewData["ActiveNav"] = (activeNav == "participants" || activeNav == "events") ? activeNav : "events";
            var model = _eventService.GetEventDashboard(id, CurrentLoginId, CurrentOrgName);
            if (model == null)
            {
                TempData["ErrorMessage"] = "We could not find that event for your organization.";
                return RedirectToAction(nameof(History));
            }

            return View(model);
        }

        public IActionResult ManageEvent(int? id = null)
        {
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            if (currentEvent == null)
            {
                return NoOrganizationAccess();
            }
            if (currentEvent.Id == 0)
            {
                return RedirectToAction(nameof(CreateEvent));
            }

            var model = new OrganizerManageEventViewModel
            {
                Event = currentEvent,
                LifecycleStatuses = OrganizerSampleData.LifecycleStatuses
            };
            return View(model);
        }

        [HttpGet]
        public IActionResult CreateEvent()
        {
            var model = new OrganizerCreateEventViewModel
            {
                Categories = OrganizerSampleData.EventCategories
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateEvent(OrganizerCreateEventViewModel model, IFormFile posterFile = null)
        {
            ModelState.Remove("posterFile");
            model.Categories = OrganizerSampleData.EventCategories;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var posterUrl = SavePosterFile(posterFile);
                var eventId = _eventService.CreateEvent(model, posterUrl, CurrentLoginId, CurrentOrgName);
                var isDraft = string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase);
                TempData["SuccessMessage"] = isDraft
                    ? $"Event '{model.Title}' saved as draft."
                    : $"Event '{model.Title}' published with status 'Registration Open'.";
                return RedirectToAction(nameof(ManageEvent), new { id = eventId });
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while creating the event.";
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult EditEvent(int id)
        {
            try
            {
                var model = _eventService.GetEventForEdit(id, CurrentLoginId, CurrentOrgName);
                return View("CreateEvent", model);
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
                return RedirectToAction(nameof(History));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(History));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditEvent(OrganizerCreateEventViewModel model, IFormFile posterFile = null)
        {
            ModelState.Remove("posterFile");
            model.Categories = OrganizerSampleData.EventCategories;

            if (!ModelState.IsValid)
            {
                return View("CreateEvent", model);
            }

            try
            {
                var newPosterUrl = SavePosterFile(posterFile);
                _eventService.UpdateEvent(model, newPosterUrl, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = $"Event '{model.Title}' has been updated.";
                return RedirectToAction(nameof(ManageEvent), new { id = model.Id });
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while updating the event.";
            }

            return View("CreateEvent", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateEventStatus(int id, string status, string cancellationReason)
        {
            try
            {
                _eventService.UpdateEventStatus(id, status, CurrentLoginId, CurrentOrgName, cancellationReason);
                TempData["SuccessMessage"] = $"Event status updated to '{status}'.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to update event status.";
            }

            return RedirectToAction(nameof(ManageEvent), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelEvent(int id, string cancellationReason)
        {
            try
            {
                _eventService.CancelEvent(id, cancellationReason, CurrentLoginId, CurrentOrgName);
                TempData["SuccessMessage"] = "Event has been cancelled and the cancellation reason has been recorded.";
            }
            catch (UnauthorizedAccessException)
            {
                TempData["ErrorMessage"] = "You do not have access to that event.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to cancel event.";
            }

            return RedirectToAction(nameof(ManageEvent), new { id });
        }

        public IActionResult Events()
        {
            return RedirectToAction(nameof(ScanPass));
        }

        public IActionResult Reports(int? id = null)
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            if (currentEvent == null)
            {
                return NoOrganizationAccess();
            }

            var participants = _eventService.GetEventParticipants(currentEvent.Id, CurrentLoginId, CurrentOrgName);

            var model = new OrganizerReportsViewModel
            {
                CurrentEvent = currentEvent,
                Events = events,
                Participants = participants
            };
            return View(model);
        }

        public IActionResult History(string search = null, string status = "All")
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName, search, status);
            var model = new OrganizerEventsListViewModel
            {
                Events = events,
                SearchQuery = search,
                StatusFilter = string.IsNullOrWhiteSpace(status) ? "All" : status
            };
            return View(model);
        }

        [HttpGet]
        public IActionResult Organization()
        {
            var model = _userService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            if (model.Id <= 0)
            {
                return NoOrganizationAccess();
            }
            if (string.Equals(this._session?.GetString("UserRole"), "Staff", StringComparison.OrdinalIgnoreCase))
            {
                model.CanEdit = false;
            }
            if (model.Id > 0)
            {
                this._session?.SetString("OrganizationName", model.Name ?? string.Empty);
                this._session?.SetString("OrganizationLogoUrl", model.LogoUrl ?? string.Empty);
            }
            LoadRecovery(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Organization(OrganizationProfileViewModel model, IFormFile logoFile = null)
        {
            if (string.Equals(this._session?.GetString("UserRole"), "Staff", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Organization staff cannot modify the organization profile.";
                return RedirectToAction(nameof(Organization));
            }

            ModelState.Remove("logoFile");
            var existing = _userService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            model.OrganizationId = existing.OrganizationId;
            model.Course = existing.Course;
            model.Status = existing.Status;
            model.LogoUrl = existing.LogoUrl;
            model.CanEdit = existing.CanEdit;

            if (!ModelState.IsValid)
            {
                LoadRecovery(model);
                return View(model);
            }

            try
            {
                var newLogoUrl = SaveLogoFile(logoFile);
                var updated = _userService.UpdateOrganizationProfile(model, newLogoUrl, CurrentLoginId, CurrentOrgName);

                this._session?.SetString("OrganizationName", updated.Name ?? string.Empty);
                this._session?.SetString("OrganizationLogoUrl", updated.LogoUrl ?? string.Empty);

                if (!string.Equals(this._session?.GetString("UserRole"), "Staff", StringComparison.OrdinalIgnoreCase))
                {
                    this._session?.SetString("UserName", updated.Name ?? string.Empty);
                }

                TempData["SuccessMessage"] = $"Organization profile for '{updated.Name}' has been updated.";
                return RedirectToAction(nameof(Organization));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while updating the organization profile.";
            }

            LoadRecovery(model);
            return View(model);
        }

        /// <summary>Saves or replaces the organization's account-recovery questions.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveSecurityQuestions([Bind(Prefix = "SecurityRecoveryForm")] SecurityQuestionSetupModel model)
        {
            if (string.Equals(this._session?.GetString("UserRole"), "Staff", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Organization staff cannot change the organization's recovery questions.";
                return RedirectToAction(nameof(Organization));
            }

            var profile = _userService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            if (profile.Id <= 0)
            {
                return NoOrganizationAccess();
            }

            model ??= new SecurityQuestionSetupModel();
            if (ModelState.IsValid)
            {
                var result = _securityQuestions.SaveQuestions(RecoveryAccountTypes.Organization, profile.Id, model.Answers, model.CurrentPassword);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("SecurityRecoveryForm." + error.Key, error.Value);
                }

                if (result.Success)
                {
                    TempData["SuccessMessage"] = result.Message;
                    return RedirectToAction(nameof(Organization));
                }
            }

            LoadRecovery(profile);
            profile.SecurityRecoveryForm = model;
            return View("Organization", profile);
        }

        private void LoadRecovery(OrganizationProfileViewModel model)
        {
            if (model == null || model.Id <= 0 || !model.CanEdit)
            {
                return;
            }

            model.SecurityRecovery = _securityQuestions.GetForm(RecoveryAccountTypes.Organization, model.Id);
            model.SecurityRecoveryForm.Answers = model.SecurityRecovery.Questions
                .Select(question => new SecurityAnswerInput { QuestionId = question.QuestionId })
                .ToList();
        }

        public IActionResult Staff(string search = null, string role = "All", string status = "All", int page = 1)
        {
            var model = _staffService.GetStaffList(CurrentLoginId, search, role, status, page);
            if (!model.HasOrganization)
            {
                return NoOrganizationAccess();
            }
            return View(model);
        }

        [HttpGet]
        public IActionResult AddStaff()
        {
            try
            {
                return View(_staffService.GetAddStaffModel(CurrentLoginId));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(Staff));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddStaff(OrganizerAddStaffViewModel model)
        {
            if (!_staffService.CanManageStaff(CurrentLoginId))
            {
                TempData["ErrorMessage"] = "Only Organization Admins can add staff.";
                return RedirectToAction(nameof(Staff));
            }

            if (!ModelState.IsValid)
            {
                return View(RefillAddStaffModel(model));
            }

            try
            {
                TempData["SuccessMessage"] = _staffService.AddStaff(model, CurrentLoginId);
                return RedirectToAction(nameof(Staff));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while adding staff.";
            }

            return View(RefillAddStaffModel(model));
        }

        [HttpGet]
        public IActionResult LookupStaffStudent(string studentNumber)
        {
            var result = _staffService.LookupStudent(CurrentLoginId, studentNumber);
            return Json(result);
        }

        [HttpGet]
        public IActionResult EditStaff(int id)
        {
            try
            {
                return View(_staffService.GetStaffForEdit(id, CurrentLoginId));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(Staff));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditStaff(OrganizerEditStaffViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    _staffService.UpdateStaff(model, CurrentLoginId);
                    TempData["SuccessMessage"] = "Staff details have been updated.";
                    return RedirectToAction(nameof(Staff));
                }
                catch (InvalidDataException ex)
                {
                    TempData["ErrorMessage"] = ex.Message;
                }
                catch (Exception)
                {
                    TempData["ErrorMessage"] = "An unexpected error occurred while updating staff.";
                }
            }

            // Reload read-only fields from the database so the form re-renders correctly.
            try
            {
                var fresh = _staffService.GetStaffForEdit(model.Id, CurrentLoginId);
                fresh.Role = model.Role ?? fresh.Role;
                fresh.Status = model.Status ?? fresh.Status;
                return View(fresh);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(Staff));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeactivateStaff(int id, string returnQuery = null)
        {
            return RunStaffAction(() => _staffService.SetStaffStatus(id, activate: false, CurrentLoginId), returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReactivateStaff(int id, string returnQuery = null)
        {
            return RunStaffAction(() => _staffService.SetStaffStatus(id, activate: true, CurrentLoginId), returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveStaff(int id, string returnQuery = null)
        {
            return RunStaffAction(() => _staffService.RemoveStaff(id, CurrentLoginId), returnQuery);
        }

        private IActionResult RunStaffAction(Func<string> action, string returnQuery)
        {
            try
            {
                TempData["SuccessMessage"] = action();
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "An unexpected error occurred while updating staff.";
            }

            // Return to the same filtered/paged list the action was triggered from.
            var url = Url.Action(nameof(Staff));
            if (!string.IsNullOrWhiteSpace(returnQuery) && returnQuery.StartsWith("?"))
            {
                url += returnQuery;
            }
            return LocalRedirect(url);
        }

        private OrganizerAddStaffViewModel RefillAddStaffModel(OrganizerAddStaffViewModel model)
        {
            try
            {
                var defaults = _staffService.GetAddStaffModel(CurrentLoginId);
                model.OrganizationName = defaults.OrganizationName;
                model.OrganizationCourse = defaults.OrganizationCourse;
            }
            catch (InvalidDataException)
            {
                // Header fields are informational only.
            }
            return model;
        }

        [HttpGet]
        public IActionResult Members(string search = null, string role = "All", string status = "All", int page = 1)
        {
            var model = _staffService.GetMembersList(CurrentLoginId, CurrentOrgName, search, role, status, page);
            if (string.IsNullOrWhiteSpace(model.OrganizationName))
            {
                return NoOrganizationAccess();
            }
            return View(model);
        }

        [HttpGet]
        public IActionResult LookupMemberStudent(string studentNumber)
        {
            return Json(_staffService.LookupStudentForMember(CurrentLoginId, CurrentOrgName, studentNumber));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddMember(string studentNumber, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.AddMember(studentNumber, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while adding the member. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveMember(int id, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.RemoveMember(id, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while removing the member. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteMember(int id, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.DeleteMember(id, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while deleting the member. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReactivateMember(int id, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.ReactivateMember(id, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while restoring the member. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ApproveStudentRegistration(int id, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.ApproveStudentRegistration(id, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while approving the student registration. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RejectStudentRegistration(int id, string returnQuery = null)
        {
            try
            {
                TempData["SuccessMessage"] = _staffService.RejectStudentRegistration(id, CurrentLoginId, CurrentOrgName);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Something went wrong while rejecting the student registration. Please try again.";
            }

            return RedirectToMembers(returnQuery);
        }

        private IActionResult RedirectToMembers(string returnQuery)
        {
            var url = Url.Action(nameof(Members));
            if (!string.IsNullOrWhiteSpace(returnQuery) && returnQuery.StartsWith("?"))
            {
                url += returnQuery;
            }
            return LocalRedirect(url);
        }

        [HttpGet]
        public IActionResult Profile()
        {
            var role = this._session?.GetString("UserRole");

            // Staff users get the staff profile
            if (string.Equals(role, "Staff", StringComparison.OrdinalIgnoreCase))
            {
                var studentId = ResolveCurrentStaffUserId();
                if (studentId == null)
                {
                    return RedirectToAction("Login", "Account");
                }

                var page = _studentService.GetProfile(studentId.Value);
                return View(page);
            }

            // Organization accounts manage their details on the Organization page
            return RedirectToAction(nameof(Organization));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateProfile([Bind(Prefix = "Form")] ProfileFormModel form, IFormFile avatar = null)
        {
            ModelState.Remove("avatar");
            var studentId = ResolveCurrentStaffUserId();
            if (studentId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            form ??= new ProfileFormModel();
            if (avatar != null && avatar.Length > 0)
            {
                var avatarError = ValidateAvatarFile(avatar);
                if (avatarError != null)
                {
                    ModelState.AddModelError("Avatar", avatarError);
                }
            }

            if (ModelState.IsValid)
            {
                var result = _studentService.UpdateProfile(studentId.Value, form);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("Form." + error.Key, error.Value);
                }

                if (result.Success)
                {
                    if (avatar != null && avatar.Length > 0)
                    {
                        SaveStaffAvatar(studentId.Value, avatar);
                    }
                    if (!string.IsNullOrWhiteSpace(form.FullName))
                    {
                        this._session?.SetString("UserName", form.FullName.Trim());
                    }
                    TempData["SuccessMessage"] = result.Message;
                    return RedirectToAction(nameof(Profile));
                }
            }

            var page = _studentService.GetProfile(studentId.Value);
            page.Form = form;
            return View("Profile", page);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ChangePassword([Bind(Prefix = "Password")] ChangePasswordModel password)
        {
            var studentId = ResolveCurrentStaffUserId();
            if (studentId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            password ??= new ChangePasswordModel();
            if (ModelState.IsValid)
            {
                var result = _studentService.ChangePassword(studentId.Value, password);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("Password." + error.Key, error.Value);
                }
                if (result.Success)
                {
                    TempData["SuccessMessage"] = result.Message;
                    return RedirectToAction(nameof(Profile));
                }
            }

            var page = _studentService.GetProfile(studentId.Value);
            page.Password = new ChangePasswordModel();
            return View("Profile", page);
        }

        private int? ResolveCurrentStaffUserId()
        {
            var bySession = _studentService.ResolveUserId(CurrentLoginId);
            if (bySession.HasValue)
            {
                return bySession.Value;
            }

            var dbId = User?.FindFirst("DbId")?.Value;
            if (int.TryParse(dbId, out var parsed))
            {
                return parsed;
            }

            var identifier = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return _studentService.ResolveUserId(identifier);
        }

        private static string ValidateAvatarFile(IFormFile file)
        {
            if (file.Length > MaxAvatarBytes)
            {
                return "Choose an image that is 2 MB or smaller.";
            }

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            var allowed = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            if (string.IsNullOrWhiteSpace(ext) || !allowed.Contains(ext))
            {
                return "Use a PNG, JPEG or WebP image.";
            }

            return null;
        }

        private void SaveStaffAvatar(int studentId, IFormFile file)
        {
            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            var webRoot = _env?.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var folder = Path.Combine(webRoot, "uploads", "avatars");
            Directory.CreateDirectory(folder);

            var fileName = $"{studentId}-{Guid.NewGuid():N}{ext}";
            using (var target = new FileStream(Path.Combine(folder, fileName), FileMode.Create))
            {
                file.CopyTo(target);
            }

            _studentService.SetAvatar(studentId, $"{AvatarFolder}/{fileName}");
        }

        private string SavePosterFile(IFormFile posterFile)
        {
            if (posterFile == null || posterFile.Length == 0)
            {
                return null;
            }
            if (posterFile.Length > MaxImageBytes)
            {
                throw new InvalidDataException("Event poster must be 5 MB or smaller.");
            }

            var allowedExtensions = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            var ext = Path.GetExtension(posterFile.FileName)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(ext) || !allowedExtensions.Contains(ext))
            {
                throw new InvalidDataException("Event poster must be a PNG, JPEG, or WebP image file.");
            }

            var webRoot = _env?.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsFolder = Path.Combine(webRoot, "uploads", "posters");
            Directory.CreateDirectory(uploadsFolder);

            var uniqueName = $"poster-{Guid.NewGuid():N}{ext}";
            var filePath = Path.Combine(uploadsFolder, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                posterFile.CopyTo(stream);
            }

            return $"/uploads/posters/{uniqueName}";
        }

        private string SaveLogoFile(IFormFile logoFile)
        {
            if (logoFile == null || logoFile.Length == 0)
            {
                return null;
            }
            if (logoFile.Length > MaxImageBytes)
            {
                throw new InvalidDataException("Organization logo must be 5 MB or smaller.");
            }

            var allowedExtensions = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            var ext = Path.GetExtension(logoFile.FileName)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(ext) || !allowedExtensions.Contains(ext))
            {
                throw new InvalidDataException("Organization logo must be a PNG, JPEG, or WebP image file.");
            }

            var webRoot = _env?.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsFolder = Path.Combine(webRoot, "uploads", "logos");
            Directory.CreateDirectory(uploadsFolder);

            var uniqueName = $"logo-{Guid.NewGuid():N}{ext}";
            var filePath = Path.Combine(uploadsFolder, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                logoFile.CopyTo(stream);
            }

            return $"/uploads/logos/{uniqueName}";
        }
    }
}
