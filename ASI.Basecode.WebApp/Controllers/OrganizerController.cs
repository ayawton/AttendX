using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Organizer;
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

namespace ASI.Basecode.WebApp.Controllers
{
    [AllowAnonymous]
    public class OrganizerController : ControllerBase<OrganizerController>
    {
        private readonly IUserService _userService;
        private readonly IEventService _eventService;
        private readonly IWebHostEnvironment _env;

        public OrganizerController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IUserService userService,
                              IEventService eventService,
                              IWebHostEnvironment env,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _userService = userService;
            _eventService = eventService;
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

        public IActionResult Index(int? id = null)
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            var organizerSummary = _eventService.GetOrganizerSummary(CurrentLoginId, CurrentOrgName);

            var model = new OrganizerDashboardViewModel
            {
                Organizer = organizerSummary,
                CurrentEvent = currentEvent,
                Events = events,
                LatestCheckIns = _eventService.GetLatestCheckIns(currentEvent.Id)
            };
            return View(model);
        }

        public IActionResult ScanPass(int? id = null)
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);

            var model = new OrganizerScanPassViewModel
            {
                CurrentEvent = currentEvent,
                Events = events,
                SamplePasses = OrganizerSampleData.SamplePasses
            };
            return View(model);
        }

        public IActionResult EventQr(int? id = null)
        {
            var model = new OrganizerEventQrViewModel
            {
                Event = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName)
            };
            return View(model);
        }

        public IActionResult Participants(int? id = null, string search = null, string status = "All", string attendance = "All", string tab = "participants")
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
            var participants = _eventService.GetEventParticipants(currentEvent.Id, search, status, attendance);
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
        public IActionResult ManualRegisterParticipant(int eventId, string studentNumber)
        {
            try
            {
                _eventService.RegisterWalkInStudent(eventId, studentNumber);
                TempData["SuccessMessage"] = $"Student '{studentNumber}' has been manually registered for the event.";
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
        public IActionResult CancelParticipantRegistration(int eventId, int registrationId, string cancellationReason)
        {
            try
            {
                _eventService.CancelParticipantRegistrationByOrganizer(registrationId, cancellationReason, CurrentLoginId);
                TempData["SuccessMessage"] = "Participant registration has been cancelled and the student has been notified.";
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
        public IActionResult RecordParticipantAttendance(int eventId, int registrationId, string attendanceStatus, string notes)
        {
            try
            {
                _eventService.RecordManualAttendance(registrationId, attendanceStatus, notes, CurrentLoginId);
                TempData["SuccessMessage"] = $"Attendance status updated to '{attendanceStatus}'.";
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

        public IActionResult RegisterWalkIn(int? id = null, string search = null)
        {
            var events = _eventService.GetOrganizerEvents(CurrentLoginId, CurrentOrgName);
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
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
        public IActionResult RegisterWalkInStudent(int eventId, string studentNumber)
        {
            try
            {
                _eventService.RegisterWalkInStudent(eventId, studentNumber);
                TempData["SuccessMessage"] = $"Student '{studentNumber}' has been registered for the event.";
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

        public IActionResult ManageEvent(int? id = null)
        {
            var currentEvent = _eventService.GetOrganizerEvent(id, CurrentLoginId, CurrentOrgName);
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
        public IActionResult CreateEvent(OrganizerCreateEventViewModel model, IFormFile posterFile)
        {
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
                var model = _eventService.GetEventForEdit(id);
                return View("CreateEvent", model);
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(History));
            }
        }

        [HttpPost]
        public IActionResult EditEvent(OrganizerCreateEventViewModel model, IFormFile posterFile)
        {
            model.Categories = OrganizerSampleData.EventCategories;

            if (!ModelState.IsValid)
            {
                return View("CreateEvent", model);
            }

            try
            {
                var newPosterUrl = SavePosterFile(posterFile);
                _eventService.UpdateEvent(model, newPosterUrl, CurrentLoginId);
                TempData["SuccessMessage"] = $"Event '{model.Title}' has been updated.";
                return RedirectToAction(nameof(ManageEvent), new { id = model.Id });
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
        public IActionResult UpdateEventStatus(int id, string status, string cancellationReason)
        {
            try
            {
                _eventService.UpdateEventStatus(id, status, cancellationReason);
                TempData["SuccessMessage"] = $"Event status updated to '{status}'.";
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
        public IActionResult CancelEvent(int id, string cancellationReason)
        {
            try
            {
                _eventService.CancelEvent(id, cancellationReason);
                TempData["SuccessMessage"] = "Event has been cancelled and the cancellation reason has been recorded.";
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
            var participants = _eventService.GetEventParticipants(currentEvent.Id);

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

        public IActionResult Organization()
        {
            var profile = _eventService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            return View(profile);
        }

        [HttpPost]
        public IActionResult UpdateOrganization(OrganizationProfileViewModel model)
        {
            try
            {
                _eventService.UpdateOrganizationProfile(model, CurrentLoginId, CurrentOrgName);
                if (!string.IsNullOrWhiteSpace(model?.Name))
                {
                    this._session?.SetString("OrganizationName", model.Name.Trim());
                }
                TempData["SuccessMessage"] = $"Organization profile for '{model.Name}' has been updated.";
                return RedirectToAction(nameof(Organization));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to update organization profile.";
            }

            var currentProfile = _eventService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            currentProfile.Name = model?.Name ?? currentProfile.Name;
            currentProfile.Description = model?.Description ?? currentProfile.Description;
            currentProfile.ContactEmail = model?.ContactEmail ?? currentProfile.ContactEmail;
            currentProfile.SocialLink = model?.SocialLink ?? currentProfile.SocialLink;
            return View("Organization", currentProfile);
        }

        public IActionResult Staff()
        {
            var staffList = _eventService.GetOrganizationStaff(CurrentLoginId, CurrentOrgName);
            var model = new OrganizerStaffListViewModel
            {
                Staff = staffList,
                CurrentPage = 1,
                TotalPages = 1
            };
            return View(model);
        }

        [HttpGet]
        public IActionResult AddStaff()
        {
            var model = new OrganizerAddStaffViewModel
            {
                Roles = OrganizerSampleData.StaffRoles,
                AssignedEvents = OrganizerSampleData.StaffAssignedEvents,
                AccountStatuses = OrganizerSampleData.StaffAccountStatuses
            };
            return View(model);
        }

        [HttpPost]
        public IActionResult AddStaff(string studentIdNumber, string fullName, string email, string role, string assignedEvent, string accountStatus)
        {
            var model = new OrganizerAddStaffViewModel
            {
                Roles = OrganizerSampleData.StaffRoles,
                AssignedEvents = OrganizerSampleData.StaffAssignedEvents,
                AccountStatuses = OrganizerSampleData.StaffAccountStatuses
            };

            try
            {
                _userService.AssignStudentAsStaff(studentIdNumber, role, accountStatus);
                TempData["SuccessMessage"] = $"Student ID '{studentIdNumber}' has been granted {role ?? "Staff"} permissions.";
                return RedirectToAction(nameof(Staff));
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Unable to update staff permissions.";
            }

            return View(model);
        }

        public IActionResult Members()
        {
            var orgProfile = _eventService.GetOrganizationProfile(CurrentLoginId, CurrentOrgName);
            var members = _eventService.GetOrganizationMembersList(CurrentLoginId, CurrentOrgName);
            var model = new OrganizerMembersListViewModel
            {
                OrganizationName = orgProfile.Name,
                Members = members,
                TotalRecords = members.Count,
                CurrentPage = 1,
                TotalPages = 1
            };
            return View(model);
        }

        public IActionResult Profile()
        {
            var organizerSummary = _eventService.GetOrganizerSummary(CurrentLoginId, CurrentOrgName);
            var model = new OrganizerProfilePageViewModel
            {
                Organizer = organizerSummary
            };
            return View(model);
        }

        private string SavePosterFile(IFormFile posterFile)
        {
            if (posterFile == null || posterFile.Length == 0)
            {
                return null;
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
    }
}
