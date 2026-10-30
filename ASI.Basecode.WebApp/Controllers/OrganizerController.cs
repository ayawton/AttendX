using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Organizer workspace screens (Dashboard, Scan student pass, Event QR, Register walk-in,
    /// Manage event, Create event, Event reports, Event history,
    /// Organization profile, Organization staff, Add staff, Organization members, My profile).
    /// </summary>
    [AllowAnonymous]
    public class OrganizerController : ControllerBase<OrganizerController>
    {
        private readonly IUserService _userService;

        public OrganizerController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IUserService userService,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            _userService = userService;
        }

        /// <summary>Page 1: Organizer dashboard.</summary>
        public IActionResult Index(int id = 1)
        {
            var model = new OrganizerDashboardViewModel
            {
                Organizer = OrganizerSampleData.Organizer,
                CurrentEvent = OrganizerSampleData.GetEvent(id),
                Events = OrganizerSampleData.Events,
                LatestCheckIns = OrganizerSampleData.LatestCheckIns
            };
            return View(model);
        }

        /// <summary>Page 2: Scan student pass.</summary>
        public IActionResult ScanPass(int id = 1)
        {
            var model = new OrganizerScanPassViewModel
            {
                CurrentEvent = OrganizerSampleData.GetEvent(id),
                Events = OrganizerSampleData.Events,
                SamplePasses = OrganizerSampleData.SamplePasses
            };
            return View(model);
        }

        /// <summary>Page 3: Event QR.</summary>
        public IActionResult EventQr(int id = 1)
        {
            var model = new OrganizerEventQrViewModel
            {
                Event = OrganizerSampleData.GetEvent(id)
            };
            return View(model);
        }

        /// <summary>Page 4: Register walk-in.</summary>
        public IActionResult RegisterWalkIn(int id = 1)
        {
            var model = new OrganizerWalkInViewModel
            {
                CurrentEvent = OrganizerSampleData.GetEvent(id),
                Events = OrganizerSampleData.Events,
                Students = OrganizerSampleData.WalkInStudents,
                TotalRecords = 24,
                CurrentPage = 1,
                TotalPages = 3
            };
            return View(model);
        }

        /// <summary>Page 5 & Page 8: Manage event (Event details and operations).</summary>
        public IActionResult ManageEvent(int id = 1)
        {
            var model = new OrganizerManageEventViewModel
            {
                Event = OrganizerSampleData.GetEvent(id),
                LifecycleStatuses = OrganizerSampleData.LifecycleStatuses
            };
            return View(model);
        }

        /// <summary>Page 6: Create event.</summary>
        public IActionResult CreateEvent()
        {
            var model = new OrganizerCreateEventViewModel
            {
                Categories = OrganizerSampleData.EventCategories
            };
            return View(model);
        }

        /// <summary>Redirects Events tab to ScanPass (QR scanner) by default.</summary>
        public IActionResult Events()
        {
            return RedirectToAction(nameof(ScanPass));
        }

        /// <summary>Page 9: Event reports (defaults to Student developer meetup, id = 6).</summary>
        public IActionResult Reports(int id = 6)
        {
            var model = new OrganizerReportsViewModel
            {
                CurrentEvent = OrganizerSampleData.GetEvent(id),
                Events = OrganizerSampleData.Events
            };
            return View(model);
        }

        /// <summary>Page 10: Event history.</summary>
        public IActionResult History()
        {
            var model = new OrganizerEventsListViewModel
            {
                Events = OrganizerSampleData.Events
            };
            return View(model);
        }

        /// <summary>Page 11: Organization profile.</summary>
        public IActionResult Organization()
        {
            return View(OrganizerSampleData.OrganizationProfile);
        }

        /// <summary>Page 12: Organization staff list.</summary>
        public IActionResult Staff()
        {
            var model = new OrganizerStaffListViewModel
            {
                Staff = OrganizerSampleData.Staff
            };
            return View(model);
        }

        /// <summary>Page 13: Add staff (GET).</summary>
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

        /// <summary>Page 13: Add staff (POST) - grants Staff permission to a student account by Student ID Number.</summary>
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

        /// <summary>Page 14: Organization members list.</summary>
        public IActionResult Members()
        {
            var model = new OrganizerMembersListViewModel
            {
                OrganizationName = OrganizerSampleData.Organizer.OrganizationName,
                Members = OrganizerSampleData.Members,
                TotalRecords = 18,
                CurrentPage = 1,
                TotalPages = 2
            };
            return View(model);
        }

        /// <summary>Page 15: Organizer My profile.</summary>
        public IActionResult Profile()
        {
            var model = new OrganizerProfilePageViewModel
            {
                Organizer = OrganizerSampleData.Organizer
            };
            return View(model);
        }
    }
}
