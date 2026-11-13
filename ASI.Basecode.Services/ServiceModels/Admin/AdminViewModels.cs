using System;
using System.Collections.Generic;

namespace ASI.Basecode.Services.ServiceModels.Admin
{
    /// <summary>Outcome of an admin action, shown to the administrator as a message.</summary>
    public class AdminResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }

        public static AdminResult Ok(string message) => new AdminResult { Success = true, Message = message };
        public static AdminResult Fail(string message) => new AdminResult { Success = false, Message = message };
    }

    public class AdminOrganizationOption
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    // ---------------------------------------------------------------- Users

    public class AdminUserRowViewModel
    {
        public int Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string FullName { get; set; }
        public string Initials { get; set; }

        /// <summary>Profile picture path relative to wwwroot (users.avatar_url); empty when the user has none.</summary>
        public string AvatarUrl { get; set; }
        public string LoginId { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }

        /// <summary>Role id stored in users.user_id: Student, Staff, Officer, Organizer or Admin.</summary>
        public string Role { get; set; }
        public string RoleLabel { get; set; }

        /// <summary>Active, Pending, Inactive, or Rejected.</summary>
        public string Status { get; set; }
        public bool IsActive { get; set; }
        public DateTime JoinedDate { get; set; }
        public string OrganizationName { get; set; }
        public int? OrganizationId { get; set; }

        /// <summary>True for the administrator who is looking at the page (cannot deactivate or demote themselves).</summary>
        public bool IsSelf { get; set; }
    }

    public class AdminUsersPageViewModel
    {
        public IList<AdminUserRowViewModel> Users { get; set; } = new List<AdminUserRowViewModel>();
        public IList<AdminOrganizationOption> Organizations { get; set; } = new List<AdminOrganizationOption>();
        public string Query { get; set; }
        public string RoleFilter { get; set; }
        public string StatusFilter { get; set; }
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }

        /// <summary>Users matching the current search and filters, across all pages.</summary>
        public int FilteredTotal { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 100;
        public int TotalPages { get; set; } = 1;
    }

    /// <summary>Posted by the Add user and Edit user forms.</summary>
    public class AdminUserFormModel
    {
        public int Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string LoginId { get; set; }
        public string Program { get; set; }
        public string Role { get; set; }
        public int? OrganizationId { get; set; }

        /// <summary>Required when adding a user; when editing, leave blank to keep the current password.</summary>
        public string Password { get; set; }
    }

    // -------------------------------------------------------- Organizations

    public class AdminOrganizationRowViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Initials { get; set; }
        public string Code { get; set; }
        public string Program { get; set; }
        public string ContactEmail { get; set; }
        public string AdminFirstName { get; set; }
        public string AdminLastName { get; set; }
        public string AdminName { get; set; }
        public string Status { get; set; }
        public bool IsActive { get; set; }
        public bool IsPending => string.Equals(Status, "Pending", StringComparison.OrdinalIgnoreCase);
        public bool IsRejected => string.Equals(Status, "Rejected", StringComparison.OrdinalIgnoreCase);
        public DateTime RegisteredOn { get; set; }
        public int MemberCount { get; set; }
        public int EventCount { get; set; }
    }

    public class AdminOrganizationsPageViewModel
    {
        public IList<AdminOrganizationRowViewModel> Organizations { get; set; } = new List<AdminOrganizationRowViewModel>();
        public string Query { get; set; }
        public string StatusFilter { get; set; }
        public string ProgramFilter { get; set; }
        public IList<string> Programs { get; set; } = new List<string>();
        public int PendingCount { get; set; }
        public int ActiveCount { get; set; }
        public int InactiveCount { get; set; }
        public int RejectedCount { get; set; }
    }

    /// <summary>Posted by the Edit organization form.</summary>
    public class AdminOrganizationFormModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Program { get; set; }
        public string ContactEmail { get; set; }
        public string AdminFirstName { get; set; }
        public string AdminLastName { get; set; }

        /// <summary>Optional. When filled in, replaces the organization's login password.</summary>
        public string NewPassword { get; set; }
    }

    // ----------------------------------------------------------- Activity log

    public class AdminLogItemViewModel
    {
        public int Id { get; set; }
        public DateTime When { get; set; }
        public string Module { get; set; }
        public string Action { get; set; }
        public string Details { get; set; }
        public string ActorName { get; set; }

        /// <summary>CSS suffix for the timeline node: create, modify, delete or override.</summary>
        public string NodeKind { get; set; }

        /// <summary>CSS suffix for the badge: approved, updated, inactive or override.</summary>
        public string BadgeKind { get; set; }
    }

    public class AdminLogsPageViewModel
    {
        public IList<AdminLogItemViewModel> Items { get; set; } = new List<AdminLogItemViewModel>();
        public string Query { get; set; }
        public string ModuleFilter { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Total { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
        public int TotalPages { get; set; } = 1;
        public IList<string> Modules { get; set; } = new List<string>();
    }

    // ------------------------------------------------------------------ Pager

    /// <summary>Everything the shared numbered pager needs: where it is, and the filters to keep in each link.</summary>
    public class AdminPagerViewModel
    {
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int Total { get; set; }
        public int PageSize { get; set; }
        public string Controller { get; set; } = "Admin";
        public string Action { get; set; }

        /// <summary>Current search and filter values, repeated in every page link ("page" is added per link).</summary>
        public IDictionary<string, string> Query { get; set; } = new Dictionary<string, string>();
    }

    // -------------------------------------------------------------- Dashboard

    public class AdminDashboardViewModel
    {
        public int Students { get; set; }
        public int StaffAndAdmins { get; set; }
        public int ActiveOrganizations { get; set; }
        public int PendingOrganizations { get; set; }
        public int InactiveOrganizations { get; set; }
        public int Events { get; set; }
        public int UpcomingOrOngoingEvents { get; set; }
        public int Attendances { get; set; }

        /// <summary>Check-ins as a share of confirmed registrations, 0 to 100.</summary>
        public double CheckInRate { get; set; }
        public IList<AdminLogItemViewModel> RecentActivity { get; set; } = new List<AdminLogItemViewModel>();
    }

    /// <summary>One event as shown on the admin Events oversight page.</summary>
    public class AdminEventCardViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }

        /// <summary>The status that applies now (Ongoing / Completed follow the clock).</summary>
        public string Status { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Venue { get; set; }
        public string Schedule { get; set; }
        public int Registered { get; set; }
        public int Capacity { get; set; }
        public string AvailabilityText { get; set; }
        public string CoverTone { get; set; }
        public string[] CoverTitleLines { get; set; }
    }

    public class AdminEventsPageViewModel
    {
        public IList<AdminEventCardViewModel> Events { get; set; } = new List<AdminEventCardViewModel>();
        public string Query { get; set; }
        public string Status { get; set; }
        public string Category { get; set; }
        public string Sort { get; set; }

        /// <summary>Category chips: the usual ones plus any other category found in the data.</summary>
        public IList<string> Categories { get; set; } = new List<string>();

        public int TotalEvents { get; set; }

        /// <summary>Events matching the current search and filters, across all pages.</summary>
        public int FilteredTotal { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 12;
        public int TotalPages { get; set; } = 1;
        public int OrganizationCount { get; set; }
        public int OngoingNow { get; set; }

        /// <summary>Average share of capacity booked across events, 0 to 100.</summary>
        public double AvgCapacityBooked { get; set; }

        /// <summary>Check-ins as a share of confirmed registrations, 0 to 100.</summary>
        public double CheckInRate { get; set; }
    }
}
