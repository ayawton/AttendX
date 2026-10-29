using System;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Services.ServiceModels.Organizer
{
    /// <summary>
    /// Static sample records that drive the organizer screens while they are UI-only.
    /// Replace the members of this class with real service calls when the screens
    /// are connected to the database.
    /// </summary>
    public static class OrganizerSampleData
    {
        public static OrganizerSummaryViewModel Organizer { get; } = new OrganizerSummaryViewModel
        {
            FullName = "Jamie Dela Cruz",
            Initials = "JD",
            Role = "Organization admin",
            OrganizationName = "Campus Computing Society",
            Email = "jamie@example.edu",
            Phone = string.Empty,
            AccountStatus = "Active"
        };

        public static OrganizationProfileViewModel OrganizationProfile { get; } = new OrganizationProfileViewModel
        {
            Name = "Campus Computing Society",
            Status = "Active",
            Description = "A community of student builders, curious thinkers, and people who love technology.",
            ContactEmail = "computing@example.edu",
            SocialLink = string.Empty
        };

        public static IList<StaffItemViewModel> Staff { get; } = new List<StaffItemViewModel>
        {
            new StaffItemViewModel
            {
                Id = 1,
                FullName = "Jamie Dela Cruz",
                Email = "jamie@example.edu",
                Role = "Organization admin",
                AssignedEvent = "Campus innovation summit",
                AccountStatus = "Active"
            },
            new StaffItemViewModel
            {
                Id = 2,
                FullName = "Sam Rivera",
                Email = "sam@example.edu",
                Role = "Event staff",
                AssignedEvent = "Campus innovation summit",
                AccountStatus = "Active"
            },
            new StaffItemViewModel
            {
                Id = 3,
                FullName = "Pat Torres",
                Email = "pat@example.edu",
                Role = "Officer",
                AssignedEvent = "Unassigned",
                AccountStatus = "Active"
            }
        };

        public static IList<string> StaffRoles { get; } = new List<string>
        {
            "Event staff",
            "Officer",
            "Organization admin"
        };

        public static IList<string> StaffAssignedEvents { get; } = new List<string>
        {
            "Unassigned",
            "Campus innovation summit",
            "Build your first web app",
            "Research, one question at a time",
            "Student developer meetup"
        };

        public static IList<string> StaffAccountStatuses { get; } = new List<string>
        {
            "Active",
            "Inactive"
        };

        public static IList<OrganizationMemberItemViewModel> Members { get; } = new List<OrganizationMemberItemViewModel>
        {
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01087", FullName = "Alex Reyes", Program = "BS Computer Science" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01100", FullName = "Mika Santos", Program = "BS Computer Science" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01101", FullName = "Daniel Cruz", Program = "BS Information Technology" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01102", FullName = "Sofia Lim", Program = "BS Business Administration" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01103", FullName = "Gabriel Garcia", Program = "BS Computer Science" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01104", FullName = "Isabella Tan", Program = "BS Information Technology" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01105", FullName = "Rafael Mendoza", Program = "BS Business Administration" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01106", FullName = "Chloe Villanueva", Program = "BS Computer Science" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01107", FullName = "Luis Navarro", Program = "BS Information Technology" },
            new OrganizationMemberItemViewModel { StudentNumber = "2024-01108", FullName = "Andrea Ramos", Program = "BS Business Administration" }
        };

        public static IList<OrganizerEventViewModel> Events { get; } = new List<OrganizerEventViewModel>
        {
            new OrganizerEventViewModel
            {
                Id = 6,
                Title = "Student developer meetup",
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Draft",
                Start = new DateTime(2026, 10, 24, 14, 0, 0),
                End = new DateTime(2026, 10, 24, 16, 0, 0),
                Venue = "Learning commons",
                Description = "A relaxed afternoon to share projects and meet other student developers.",
                RegistrationDeadline = "Oct 23, 2026, 6:00 PM PHT",
                WaitlistState = "Enabled",
                TotalRegistrations = 0,
                CheckedIn = 0,
                AvailableCapacity = 50,
                Capacity = 50,
                NotCheckedIn = 0,
                PresentCount = 0,
                LateCount = 0,
                ExcusedCount = 0,
                WaitlistedCount = 0,
                ReportState = "In progress; absentees are determined after completion"
            },
            new OrganizerEventViewModel
            {
                Id = 4,
                Title = "Research, one question at a time",
                Organization = "Campus Computing Society",
                Category = "Academic",
                Status = "Published",
                Start = new DateTime(2026, 10, 18, 10, 0, 0),
                End = new DateTime(2026, 10, 18, 12, 0, 0),
                Venue = "Learning commons",
                Description = "A relaxed session on turning a curious question into a research plan. Bring a topic you care about and leave with a first outline.",
                RegistrationDeadline = "Oct 17, 2026, 6:00 PM PHT",
                WaitlistState = "Disabled",
                TotalRegistrations = 26,
                CheckedIn = 0,
                AvailableCapacity = 74,
                Capacity = 100,
                NotCheckedIn = 26,
                PresentCount = 0,
                LateCount = 0,
                ExcusedCount = 0,
                WaitlistedCount = 0,
                ReportState = "In progress; absentees are determined after completion"
            },
            new OrganizerEventViewModel
            {
                Id = 2,
                Title = "Build your first web app",
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Published",
                Start = new DateTime(2026, 10, 14, 13, 0, 0),
                End = new DateTime(2026, 10, 14, 17, 0, 0),
                Venue = "Computer laboratory 2",
                Description = "Turn a small idea into a working web application. Join a practical afternoon of coding, peer feedback, and building with fellow students.",
                RegistrationDeadline = "Oct 13, 2026, 6:00 PM PHT",
                WaitlistState = "Enabled",
                TotalRegistrations = 42,
                CheckedIn = 0,
                AvailableCapacity = 38,
                Capacity = 80,
                NotCheckedIn = 42,
                PresentCount = 0,
                LateCount = 0,
                ExcusedCount = 0,
                WaitlistedCount = 0,
                ReportState = "In progress; absentees are determined after completion"
            },
            new OrganizerEventViewModel
            {
                Id = 1,
                Title = "Campus innovation summit",
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Ongoing",
                Start = new DateTime(2026, 10, 10, 9, 0, 0),
                End = new DateTime(2026, 10, 10, 17, 0, 0),
                Venue = "University auditorium",
                Description = "A day of ideas, conversations, and hands-on learning. Meet student builders, hear from campus innovators, and explore the projects shaping our community.",
                RegistrationDeadline = "Oct 9, 2026, 6:00 PM PHT",
                WaitlistState = "Enabled",
                TotalRegistrations = 96,
                CheckedIn = 67,
                AvailableCapacity = 54,
                Capacity = 150,
                NotCheckedIn = 29,
                PresentCount = 62,
                LateCount = 5,
                ExcusedCount = 0,
                WaitlistedCount = 0,
                ReportState = "In progress; absentees are determined after completion"
            },
            new OrganizerEventViewModel
            {
                Id = 7,
                Title = "Community coding day",
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Completed",
                Start = new DateTime(2026, 10, 3, 9, 0, 0),
                End = new DateTime(2026, 10, 3, 16, 0, 0),
                Venue = "Computer laboratory 2",
                Description = "An open community coding day for students to pair up, solve problems, and share tools.",
                RegistrationDeadline = "Oct 2, 2026, 6:00 PM PHT",
                WaitlistState = "Enabled",
                TotalRegistrations = 90,
                CheckedIn = 84,
                AvailableCapacity = 30,
                Capacity = 120,
                NotCheckedIn = 6,
                PresentCount = 80,
                LateCount = 4,
                ExcusedCount = 0,
                WaitlistedCount = 0,
                ReportState = "Completed; final attendance recorded"
            }
        };

        public static OrganizerEventViewModel GetEvent(int id)
        {
            return Events.FirstOrDefault(e => e.Id == id) ?? Events.First(e => e.Id == 1);
        }

        public static IList<CheckInItemViewModel> LatestCheckIns { get; } = new List<CheckInItemViewModel>
        {
            new CheckInItemViewModel
            {
                Initials = "MS",
                FullName = "Mika Santos",
                StudentNumber = "2024-01100",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            },
            new CheckInItemViewModel
            {
                Initials = "DC",
                FullName = "Daniel Cruz",
                StudentNumber = "2024-01101",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            },
            new CheckInItemViewModel
            {
                Initials = "SL",
                FullName = "Sofia Lim",
                StudentNumber = "2024-01102",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            },
            new CheckInItemViewModel
            {
                Initials = "GG",
                FullName = "Gabriel Garcia",
                StudentNumber = "2024-01103",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            },
            new CheckInItemViewModel
            {
                Initials = "IT",
                FullName = "Isabella Tan",
                StudentNumber = "2024-01104",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            },
            new CheckInItemViewModel
            {
                Initials = "RM",
                FullName = "Rafael Mendoza",
                StudentNumber = "2024-01105",
                Method = "QR",
                Status = "Present",
                CheckInTime = "9:00 AM"
            }
        };

        public static IList<string> SamplePasses { get; } = new List<string>
        {
            "Alex Reyes · 2024-01087",
            "Mika Santos · 2024-01100",
            "Daniel Cruz · 2024-01101",
            "Sofia Lim · 2024-01102"
        };

        public static IList<WalkInStudentViewModel> WalkInStudents { get; } = new List<WalkInStudentViewModel>
        {
            new WalkInStudentViewModel { StudentNumber = "2024-01195", FullName = "Joshua Flores H.", Program = "BS Business Administration" },
            new WalkInStudentViewModel { StudentNumber = "2024-01196", FullName = "Mika Santos I.", Program = "BS Computer Science" },
            new WalkInStudentViewModel { StudentNumber = "2024-01197", FullName = "Daniel Cruz I.", Program = "BS Information Technology" },
            new WalkInStudentViewModel { StudentNumber = "2024-01198", FullName = "Sofia Lim I.", Program = "BS Business Administration" },
            new WalkInStudentViewModel { StudentNumber = "2024-01199", FullName = "Gabriel Garcia I.", Program = "BS Computer Science" },
            new WalkInStudentViewModel { StudentNumber = "2024-01200", FullName = "Isabella Tan I.", Program = "BS Information Technology" },
            new WalkInStudentViewModel { StudentNumber = "2024-01201", FullName = "Rafael Mendoza I.", Program = "BS Business Administration" },
            new WalkInStudentViewModel { StudentNumber = "2024-01202", FullName = "Chloe Villanueva I.", Program = "BS Computer Science" },
            new WalkInStudentViewModel { StudentNumber = "2024-01203", FullName = "Luis Navarro I.", Program = "BS Information Technology" },
            new WalkInStudentViewModel { StudentNumber = "2024-01204", FullName = "Andrea Ramos I.", Program = "BS Business Administration" }
        };

        public static IList<string> LifecycleStatuses { get; } = new List<string>
        {
            "Draft",
            "Published",
            "Ongoing",
            "Completed",
            "Cancelled"
        };

        public static IList<string> EventCategories { get; } = new List<string>
        {
            "Tech",
            "Academic",
            "Cultural",
            "Sports"
        };
    }
}
