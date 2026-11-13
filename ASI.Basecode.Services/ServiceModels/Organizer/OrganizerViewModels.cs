using ASI.Basecode.Services.ServiceModels.Security;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace ASI.Basecode.Services.ServiceModels.Organizer
{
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

    public class OrganizationProfileViewModel
    {
        public int Id { get; set; }

        public string OrganizationId { get; set; }

        public string Course { get; set; }

        [Required(ErrorMessage = "Organization name is required.")]
        [StringLength(150, ErrorMessage = "Organization name cannot exceed 150 characters.")]
        public string Name { get; set; }

        public string Status { get; set; } = "Active";

        [Required(ErrorMessage = "Mission and description is required.")]
        public string Description { get; set; }

        [Required(ErrorMessage = "Contact email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid contact email address.")]
        [StringLength(150, ErrorMessage = "Contact email cannot exceed 150 characters.")]
        public string ContactEmail { get; set; }

        [StringLength(100, ErrorMessage = "Admin first name cannot exceed 100 characters.")]
        public string AdminFirstName { get; set; }

        [StringLength(100, ErrorMessage = "Admin last name cannot exceed 100 characters.")]
        public string AdminLastName { get; set; }

        public string LogoUrl { get; set; }

        public string SocialLink { get; set; }

        public bool CanEdit { get; set; } = true;

        /// <summary>Current recovery questions and the curated choices, shown in the Account recovery card.</summary>
        public SecurityQuestionsFormViewModel SecurityRecovery { get; set; } = new SecurityQuestionsFormViewModel();

        /// <summary>Posted by the Account recovery form.</summary>
        public SecurityQuestionSetupModel SecurityRecoveryForm { get; set; } = new SecurityQuestionSetupModel();
    }

    public class OrganizationMemberItemViewModel
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Initials { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }
        public string MemberRole { get; set; } = "Member";
        public string RoleLabel => string.Equals(MemberRole, "Member", StringComparison.OrdinalIgnoreCase)
            ? "Member"
            : StaffRoleCatalog.Label(MemberRole);
        public string Status { get; set; } = "Active";
        public bool IsActive => string.Equals(Status, "Active", StringComparison.OrdinalIgnoreCase);
        public bool IsPending => string.Equals(Status, "Pending", StringComparison.OrdinalIgnoreCase);
        public bool IsRejected => string.Equals(Status, "Rejected", StringComparison.OrdinalIgnoreCase);
        public DateTime JoinedOn { get; set; }
        public bool IsSelf { get; set; }
    }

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
        public string PosterUrl { get; set; }
        public string CancellationReason { get; set; }
        public string RegistrationDeadline { get; set; }
        public DateTime RegistrationDeadlineDate { get; set; }
        public bool AllowWaitlist { get; set; }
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

        public bool IsNeutralStatus => Status == "Draft" || Status == "Completed" || Status == "Cancelled" || Status == "Registration Closed";
        public bool CanEdit => Status != "Completed" && Status != "Cancelled";
        public bool CanCancel => Status != "Completed" && Status != "Cancelled";

        public string Schedule =>
            Start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            + " · " + Start.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " – " + End.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " PHT";

        public string DateText => Start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        public string StartTimeText => Start.ToString("h:mm tt", CultureInfo.InvariantCulture) + " PHT";
    }

    public class CheckInItemViewModel
    {
        public string Initials { get; set; }
        public string FullName { get; set; }
        public string StudentNumber { get; set; }
        public string Program { get; set; }
        public string Method { get; set; }
        public string Status { get; set; }
        public string CheckInTime { get; set; }
        public string CheckInDateText { get; set; }
        public string RelativeTime { get; set; }
    }

    public class WalkInStudentViewModel
    {
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Program { get; set; }
    }

    public class AttendanceModificationLogItemViewModel
    {
        public DateTime When { get; set; }
        public string WhenText { get; set; }
        public string PreviousStatus { get; set; }
        public string NewStatus { get; set; }
        public string Reason { get; set; }
        public string ActorName { get; set; }
    }

    public class AttendanceHistoryEntryViewModel
    {
        public int RegistrationId { get; set; }
        public int EventId { get; set; }
        public string EventTitle { get; set; }
        public string EventDateText { get; set; }
        public string Venue { get; set; }
        public string StudentNumber { get; set; }
        public string StudentName { get; set; }
        public string Program { get; set; }
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }
        public string CheckInMethod { get; set; }
        public string CheckInTimeText { get; set; }
        public string Notes { get; set; }
        public IList<AttendanceModificationLogItemViewModel> ModificationLogs { get; set; } = new List<AttendanceModificationLogItemViewModel>();
    }

    public class ParticipantItemViewModel
    {
        public int RegistrationId { get; set; }
        public int EventId { get; set; }
        public string EventTitle { get; set; }
        public int StudentId { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Initials { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }
        public string IndividualQrCode { get; set; }
        public string RegistrationStatus { get; set; }
        public string RegistrationDateText { get; set; }
        public string CancellationReason { get; set; }
        public string CancelledAtText { get; set; }
        public string AttendanceStatus { get; set; }
        public bool HasAttendance { get; set; }
        public string AttendanceMethod { get; set; }
        public string CheckInTimeText { get; set; }
        public string AttendanceNotes { get; set; }
        public IList<AttendanceHistoryEntryViewModel> StudentAttendanceHistory { get; set; } = new List<AttendanceHistoryEntryViewModel>();
    }

    public class OrganizerParticipantsViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<ParticipantItemViewModel> Participants { get; set; } = new List<ParticipantItemViewModel>();
        public IList<WalkInStudentViewModel> CandidateStudents { get; set; } = new List<WalkInStudentViewModel>();
        public IList<AttendanceHistoryEntryViewModel> AttendanceHistory { get; set; } = new List<AttendanceHistoryEntryViewModel>();
        public string SearchQuery { get; set; }
        public string StatusFilter { get; set; } = "All";
        public string AttendanceFilter { get; set; } = "All";
        public string ActiveTab { get; set; } = "participants";
        public int TotalRecords => Participants?.Count ?? 0;
    }

    public class OrganizerDashboardViewModel
    {
        public OrganizerSummaryViewModel Organizer { get; set; }
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<CheckInItemViewModel> LatestCheckIns { get; set; } = new List<CheckInItemViewModel>();
    }

    /// <summary>Registration counts and capacity state for one event.</summary>
    public class EventRegistrationSummaryViewModel
    {
        public int ConfirmedCount { get; set; }
        public int WaitlistedCount { get; set; }
        public int CancelledCount { get; set; }
        public int Capacity { get; set; }
        public int RemainingSeats { get; set; }
        public int CapacityUtilizationPercent { get; set; }
        public string RegistrationDeadlineText { get; set; }
        public bool IsRegistrationOpen { get; set; }
        public bool WaitlistEnabled { get; set; }
        public string RegistrationStateText => IsRegistrationOpen ? "Registration open" : "Registration closed";
    }

    /// <summary>Attendance counts for the confirmed registrations of one event.</summary>
    public class EventAttendanceSummaryViewModel
    {
        public int ExpectedCount { get; set; }
        public int PresentCount { get; set; }
        public int LateCount { get; set; }
        public int ExcusedCount { get; set; }
        public int AbsentCount { get; set; }
        public int NotCheckedInCount { get; set; }
        public int CheckedInCount => PresentCount + LateCount;
        public int CheckInRatePercent { get; set; }
        public bool IsFinalized { get; set; }
    }

    /// <summary>One quick action shown on the event dashboard.</summary>
    public class EventManagementShortcutViewModel
    {
        public string Label { get; set; }
        public string Description { get; set; }
        public string Icon { get; set; }
        public string Action { get; set; }
        public int EventId { get; set; }
        public bool IsEnabled { get; set; } = true;
        public string DisabledReason { get; set; }
        public bool IsPrimary { get; set; }
    }

    /// <summary>Everything rendered on the per-event organizer dashboard.</summary>
    public class OrganizerEventDashboardViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public EventRegistrationSummaryViewModel Registration { get; set; } = new EventRegistrationSummaryViewModel();
        public EventAttendanceSummaryViewModel Attendance { get; set; } = new EventAttendanceSummaryViewModel();
        public IList<CheckInItemViewModel> RecentCheckIns { get; set; } = new List<CheckInItemViewModel>();
        public IList<EventManagementShortcutViewModel> Shortcuts { get; set; } = new List<EventManagementShortcutViewModel>();
        public bool HasEvents => Events != null && Events.Count > 0 && CurrentEvent != null && CurrentEvent.Id > 0;
    }

    public class OrganizerScanPassViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public bool CanScan { get; set; }
        public string ScanDisabledReason { get; set; }
    }

    /// <summary>Outcome of scanning one student pass, rendered on the organizer scanner page.</summary>
    public class OrganizerCheckInResultViewModel
    {
        public bool Success { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public string StudentName { get; set; }
        public string StudentNumber { get; set; }
        public string Program { get; set; }
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }
        public string CheckInTime { get; set; }
    }

    public class OrganizerWalkInViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<WalkInStudentViewModel> Students { get; set; } = new List<WalkInStudentViewModel>();
        public int TotalRecords { get; set; }
        public int CurrentPage { get; set; }
        public int TotalPages { get; set; }
    }

    public class OrganizerManageEventViewModel
    {
        public OrganizerEventViewModel Event { get; set; }
        public IList<string> LifecycleStatuses { get; set; } = new List<string>();
    }

    /// <summary>
    /// View model for Create Event & Edit Event.
    /// </summary>
    public class OrganizerCreateEventViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Event title is required.")]
        [StringLength(200, ErrorMessage = "Event title cannot exceed 200 characters.")]
        public string Title { get; set; }

        [Required(ErrorMessage = "Description is required.")]
        public string Description { get; set; }

        [Required(ErrorMessage = "Category is required.")]
        public string Category { get; set; } = "Tech";

        [Required(ErrorMessage = "Venue is required.")]
        [StringLength(200, ErrorMessage = "Venue cannot exceed 200 characters.")]
        public string Venue { get; set; }

        [Required(ErrorMessage = "Start date and time is required.")]
        public DateTime StartTime { get; set; } = DateTime.Now.Date.AddDays(7).AddHours(9);

        [Required(ErrorMessage = "End date and time is required.")]
        public DateTime EndTime { get; set; } = DateTime.Now.Date.AddDays(7).AddHours(17);

        [Required(ErrorMessage = "Registration deadline is required.")]
        public DateTime RegistrationDeadline { get; set; } = DateTime.Now.Date.AddDays(6).AddHours(18);

        [Required(ErrorMessage = "Capacity is required.")]
        [Range(1, 100000, ErrorMessage = "Capacity must be at least 1.")]
        public int Capacity { get; set; } = 100;

        public bool AllowWaitlist { get; set; }

        public string ExistingPosterUrl { get; set; }

        public string Status { get; set; }

        public string SubmitAction { get; set; }

        public bool IsEdit => Id.HasValue && Id.Value > 0;

        public IList<string> Categories { get; set; } = new List<string>
        {
            "Tech",
            "Academic",
            "Cultural",
            "Sports",
            "General"
        };
    }

    public class OrganizerEventsListViewModel
    {
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public string SearchQuery { get; set; }
        public string StatusFilter { get; set; } = "All";
        public int TotalRecords => Events.Count;
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
    }

    public class OrganizerReportsViewModel
    {
        public OrganizerEventViewModel CurrentEvent { get; set; }
        public IList<OrganizerEventViewModel> Events { get; set; } = new List<OrganizerEventViewModel>();
        public IList<ParticipantItemViewModel> Participants { get; set; } = new List<ParticipantItemViewModel>();
    }

    public class OrganizerMembersListViewModel
    {
        public string OrganizationName { get; set; }
        public string OrganizationCourse { get; set; }
        public IList<OrganizationMemberItemViewModel> Members { get; set; } = new List<OrganizationMemberItemViewModel>();
        public IList<OrganizationMemberItemViewModel> PendingRegistrations { get; set; } = new List<OrganizationMemberItemViewModel>();
        public string SearchQuery { get; set; }
        public string RoleFilter { get; set; } = "All";
        public string StatusFilter { get; set; } = "All";
        public int TotalRecords { get; set; }
        public int ActiveCount { get; set; }
        public int PendingCount { get; set; }
        public int InactiveCount { get; set; }
        public int RejectedCount { get; set; }
        public int StaffCount { get; set; }
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int FirstRecord => TotalRecords == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
        public int LastRecord => Math.Min(CurrentPage * PageSize, TotalRecords);
        public bool CanManage { get; set; } = true;
    }

    public class OrganizerProfilePageViewModel
    {
        public OrganizerSummaryViewModel Organizer { get; set; }
    }
}
