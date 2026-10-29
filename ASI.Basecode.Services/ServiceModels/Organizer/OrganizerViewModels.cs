using System;
using System.Collections.Generic;
using System.Globalization;

namespace ASI.Basecode.Services.ServiceModels.Organizer
{
    /// <summary>
    /// The signed-in organizer shown in the top bar and profile screens.
    /// </summary>
    public class OrganizerSummaryViewModel
    {
        public string FullName { get; set; }
        public string Initials { get; set; }
        public string Role { get; set; }
        public string OrganizationName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string AccountStatus { get; set; }
    }

    /// <summary>
    /// Organization details shown on the Organization profile screen.
    /// </summary>
    public class OrganizationProfileViewModel
    {
        public string Name { get; set; }
        public string Status { get; set; }
        public string Description { get; set; }
        public string ContactEmail { get; set; }
        public string SocialLink { get; set; }
    }

    /// <summary>
    /// A staff member record shown on the Organization staff table.
    /// </summary>
    public class StaffItemViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public string AssignedEvent { get; set; }
        public string AccountStatus { get; set; }
    }

    /// <summary>
    /// A student member record shown on the Organization members table.
    /// </summary>
    public class OrganizationMemberItemViewModel
    {
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Program { get; set; }
    }

    /// <summary>
    /// Summary of an organization event used in headers, selectors, tables, and operation cards.
    /// </summary>
    public class OrganizerEventViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }
        public string Status { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Venue { get; set; }
        public string Description { get; set; }
        public string RegistrationDeadline { get; set; }
        public string WaitlistState { get; set; }

        public int TotalRegistrations { get; set; }
        public int CheckedIn { get; set; }
        public int AvailableCapacity { get; set; }
        public int Capacity { get; set; }
        public int NotCheckedIn { get; set; }

        public int PresentCount { get; set; }
        public int LateCount { get; set; }
        public int ExcusedCount { get; set; }
        public int WaitlistedCount { get; set; }
        public string ReportState { get; set; }

        public bool IsNeutralStatus => Status == "Draft" || Status == "Completed" || Status == "Cancelled";

        /// <summary>e.g. "Oct 10, 2026 · 9:00 AM – 5:00 PM PHT".</summary>
        public string Schedule =>
            Start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            + " · " + Start.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " – " + End.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " PHT";

        /// <summary>e.g. "Oct 24, 2026".</summary>
        public string DateText => Start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        /// <summary>e.g. "2:00 PM PHT".</summary>
        public string StartTimeText => Start.ToString("h:mm tt", CultureInfo.InvariantCulture) + " PHT";
    }

    /// <summary>
    /// A recent participant check-in item shown on the Organizer dashboard.
    /// </summary>
    public class CheckInItemViewModel
    {
        public string Initials { get; set; }
        public string FullName { get; set; }
        public string StudentNumber { get; set; }
        public string Method { get; set; }
        public string Status { get; set; }
        public string CheckInTime { get; set; }
    }

    /// <summary>
    /// A student record shown on the Register walk-in table.
    /// </summary>
    public class WalkInStudentViewModel
    {
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Program { get; set; }
    }

    /// <summary>
    /// View model for Page 1: Organizer dashboard.
    /// </summary>
    public class OrganizerDashboardViewModel
    {
        public OrganizerSummaryViewModel Organizer { get; set; }
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<CheckInItemViewModel> LatestCheckIns { get; set; } = new List<CheckInItemViewModel>();
    }

    /// <summary>
    /// View model for Page 2: Scan student pass.
    /// </summary>
    public class OrganizerScanPassViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<string> SamplePasses { get; set; } = new List<string>();
    }

    /// <summary>
    /// View model for Page 3: Event QR.
    /// </summary>
    public class OrganizerEventQrViewModel
    {
        public OrganizerEventViewModel Event { get; set; }
    }

    /// <summary>
    /// View model for Page 4: Register walk-in.
    /// </summary>
    public class OrganizerWalkInViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<WalkInStudentViewModel> Students { get; set; } = new List<WalkInStudentViewModel>();
        public int TotalRecords { get; set; }
        public int CurrentPage { get; set; }
        public int TotalPages { get; set; }
    }

    /// <summary>
    /// View model for Page 5 & Page 8: Manage event (Event details and operations).
    /// </summary>
    public class OrganizerManageEventViewModel
    {
        public OrganizerEventViewModel Event { get; set; }
        public IList<string> LifecycleStatuses { get; set; } = new List<string>();
    }

    /// <summary>
    /// View model for Page 6: Create event.
    /// </summary>
    public class OrganizerCreateEventViewModel
    {
        public IList<string> Categories { get; set; } = new List<string>();
    }

    /// <summary>
    /// View model for Page 7 (Your events) & Page 10 (Event history).
    /// </summary>
    public class OrganizerEventsListViewModel
    {
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public int TotalRecords => Events.Count;
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
    }

    /// <summary>
    /// View model for Page 9: Event reports.
    /// </summary>
    public class OrganizerReportsViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
    }

    /// <summary>
    /// View model for Page 12: Organization staff list.
    /// </summary>
    public class OrganizerStaffListViewModel
    {
        public IList<StaffItemViewModel> Staff { get; set; } = new List<StaffItemViewModel>();
        public int TotalRecords => Staff.Count;
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
    }

    /// <summary>
    /// View model for Page 13: Add staff.
    /// </summary>
    public class OrganizerAddStaffViewModel
    {
        public IList<string> Roles { get; set; } = new List<string>();
        public IList<string> AssignedEvents { get; set; } = new List<string>();
        public IList<string> AccountStatuses { get; set; } = new List<string>();
    }

    /// <summary>
    /// View model for Page 14: Organization members list.
    /// </summary>
    public class OrganizerMembersListViewModel
    {
        public string OrganizationName { get; set; }
        public IList<OrganizationMemberItemViewModel> Members { get; set; } = new List<OrganizationMemberItemViewModel>();
        public int TotalRecords { get; set; }
        public int CurrentPage { get; set; }
        public int TotalPages { get; set; }
    }

    /// <summary>
    /// View model for Page 15: Organizer My profile.
    /// </summary>
    public class OrganizerProfilePageViewModel
    {
        public OrganizerSummaryViewModel Organizer { get; set; }
    }
}
