using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace ASI.Basecode.Services.ServiceModels.Organizer
{
    /// <summary>
    /// Staff roles stored in dbo.organization_members.member_role, with their display labels.
    /// </summary>
    public static class StaffRoleCatalog
    {
        public const string Admin = "Admin";
        public const string Officer = "Officer";
        public const string Staff = "Staff";

        public static readonly IReadOnlyList<string> All = new[] { Admin, Officer, Staff };

        public static string Label(string role)
        {
            if (string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase)) return "Organization admin";
            if (string.Equals(role, Officer, StringComparison.OrdinalIgnoreCase)) return "Officer";
            if (string.Equals(role, Staff, StringComparison.OrdinalIgnoreCase)) return "Event staff";
            return role ?? string.Empty;
        }

        public static string Description(string role)
        {
            if (string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase)) return "Full access, including the organization profile and staff management.";
            if (string.Equals(role, Officer, StringComparison.OrdinalIgnoreCase)) return "Manages events and can edit the organization profile.";
            return "Runs event operations such as check-in and walk-in registration.";
        }

        public static bool IsStaffRole(string role)
        {
            return All.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Returns the canonical role value, or null if the input is not a staff role.</summary>
        public static string Normalize(string role)
        {
            return All.FirstOrDefault(r => string.Equals(r, role?.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    public class StaffItemViewModel
    {
        /// <summary>dbo.organization_members.id</summary>
        public int Id { get; set; }
        public int UserId { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Initials { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }
        public string Role { get; set; }
        public string RoleLabel => StaffRoleCatalog.Label(Role);
        public string Status { get; set; }
        public bool IsActive => string.Equals(Status, "Active", StringComparison.OrdinalIgnoreCase);
        public DateTime AddedOn { get; set; }
        public DateTime UpdatedOn { get; set; }

        /// <summary>True when this row is the signed-in user (prevents self-lockout).</summary>
        public bool IsSelf { get; set; }
    }

    public class OrganizerStaffListViewModel
    {
        public string OrganizationName { get; set; }
        public IList<StaffItemViewModel> Staff { get; set; } = new List<StaffItemViewModel>();
        public string SearchQuery { get; set; }
        public string RoleFilter { get; set; } = "All";
        public string StatusFilter { get; set; } = "All";
        public int TotalRecords { get; set; }
        public int ActiveCount { get; set; }
        public int InactiveCount { get; set; }
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int FirstRecord => TotalRecords == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
        public int LastRecord => Math.Min(CurrentPage * PageSize, TotalRecords);

        /// <summary>Only Organization accounts and members with the Admin role can manage staff.</summary>
        public bool CanManage { get; set; }
        public bool HasOrganization { get; set; }
    }

    public class OrganizerAddStaffViewModel
    {
        [Required(ErrorMessage = "Student ID Number is required.")]
        [StringLength(50, ErrorMessage = "Student ID Number cannot exceed 50 characters.")]
        public string StudentNumber { get; set; }

        [Required(ErrorMessage = "Please select a role.")]
        public string Role { get; set; } = StaffRoleCatalog.Staff;

        public string OrganizationName { get; set; }
        public string OrganizationCourse { get; set; }
    }

    public class OrganizerEditStaffViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please select a role.")]
        public string Role { get; set; }

        [Required(ErrorMessage = "Please select a status.")]
        public string Status { get; set; } = "Active";

        // Read-only display fields (re-loaded from the database on post).
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }
        public DateTime AddedOn { get; set; }
        public DateTime UpdatedOn { get; set; }
        public bool IsSelf { get; set; }
    }

    /// <summary>Result of the live Student ID lookup on the Add Staff page.</summary>
    public class StaffStudentLookupResult
    {
        public bool Found { get; set; }
        public bool Eligible { get; set; }
        public string Message { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }
    }
}

