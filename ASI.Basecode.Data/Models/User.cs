using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class User
{
    public int Id { get; set; }

    public string UserId { get; set; }

    public string StudentNumber { get; set; }

    public string FirstName { get; set; }

    public string LastName { get; set; }

    public string Email { get; set; }

    public string PasswordHash { get; set; }

    public string Status { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public string Program { get; set; }

    public virtual ICollection<ActivityLog> ActivityLogCreatedByNavigations { get; set; } = new List<ActivityLog>();

    public virtual ICollection<ActivityLog> ActivityLogUpdatedByNavigations { get; set; } = new List<ActivityLog>();

    public virtual ICollection<Attendance> AttendanceCreatedByNavigations { get; set; } = new List<Attendance>();

    public virtual ICollection<AttendanceModificationLog> AttendanceModificationLogCreatedByNavigations { get; set; } = new List<AttendanceModificationLog>();

    public virtual ICollection<AttendanceModificationLog> AttendanceModificationLogUpdatedByNavigations { get; set; } = new List<AttendanceModificationLog>();

    public virtual ICollection<Attendance> AttendanceStudents { get; set; } = new List<Attendance>();

    public virtual ICollection<Attendance> AttendanceUpdatedByNavigations { get; set; } = new List<Attendance>();

    public virtual User CreatedByNavigation { get; set; }

    public virtual ICollection<Event> EventCreatedByNavigations { get; set; } = new List<Event>();

    public virtual ICollection<EventRegistration> EventRegistrationCreatedByNavigations { get; set; } = new List<EventRegistration>();

    public virtual ICollection<EventRegistration> EventRegistrationStudents { get; set; } = new List<EventRegistration>();

    public virtual ICollection<EventRegistration> EventRegistrationUpdatedByNavigations { get; set; } = new List<EventRegistration>();

    public virtual ICollection<Event> EventUpdatedByNavigations { get; set; } = new List<Event>();

    public virtual ICollection<User> InverseCreatedByNavigation { get; set; } = new List<User>();

    public virtual ICollection<User> InverseUpdatedByNavigation { get; set; } = new List<User>();

    public virtual ICollection<Notification> NotificationCreatedByNavigations { get; set; } = new List<Notification>();

    public virtual ICollection<Notification> NotificationUpdatedByNavigations { get; set; } = new List<Notification>();

    public virtual ICollection<Notification> NotificationUsers { get; set; } = new List<Notification>();

    public virtual ICollection<Organization> OrganizationCreatedByNavigations { get; set; } = new List<Organization>();

    public virtual ICollection<OrganizationMember> OrganizationMemberCreatedByNavigations { get; set; } = new List<OrganizationMember>();

    public virtual ICollection<OrganizationMember> OrganizationMemberUpdatedByNavigations { get; set; } = new List<OrganizationMember>();

    public virtual ICollection<OrganizationMember> OrganizationMemberUsers { get; set; } = new List<OrganizationMember>();

    public virtual ICollection<Organization> OrganizationUpdatedByNavigations { get; set; } = new List<Organization>();

    public virtual ICollection<Role> RoleCreatedByNavigations { get; set; } = new List<Role>();

    public virtual ICollection<Role> RoleUpdatedByNavigations { get; set; } = new List<Role>();

    public virtual User UpdatedByNavigation { get; set; }

    public virtual Role UserNavigation { get; set; }
}
