using System;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Services.ServiceModels.Organizer
{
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

        public static IList<OrganizationMemberItemViewModel> Members { get; } = new List<OrganizationMemberItemViewModel>();

        public static IList<OrganizerEventViewModel> Events { get; } = new List<OrganizerEventViewModel>();

        public static OrganizerEventViewModel GetEvent(int id)
        {
            return Events.FirstOrDefault(e => e.Id == id) ?? new OrganizerEventViewModel
            {
                Id = 0,
                Title = "No events created yet",
                Organization = Organizer.OrganizationName,
                Category = "General",
                Status = "Draft",
                Start = DateTime.Now.Date.AddDays(7).AddHours(9),
                End = DateTime.Now.Date.AddDays(7).AddHours(17),
                Venue = "TBA",
                Description = "Create your first event to begin accepting student registrations.",
                RegistrationDeadline = "TBA",
                WaitlistState = "Disabled",
                Capacity = 0,
                AvailableCapacity = 0,
                ReportState = "No event selected"
            };
        }

        public static IList<CheckInItemViewModel> LatestCheckIns { get; } = new List<CheckInItemViewModel>();

        public static IList<string> SamplePasses { get; } = new List<string>();

        public static IList<WalkInStudentViewModel> WalkInStudents { get; } = new List<WalkInStudentViewModel>();

        public static IList<string> LifecycleStatuses { get; } = new List<string>
        {
            "Draft",
            "Published",
            "Registration Open",
            "Registration Closed",
            "Ongoing",
            "Completed",
            "Cancelled"
        };

        public static IList<string> EventCategories { get; } = new List<string>
        {
            "Tech",
            "Academic",
            "Cultural",
            "Sports",
            "General"
        };
    }
}
