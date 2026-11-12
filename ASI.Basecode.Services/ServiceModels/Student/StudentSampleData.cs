using System;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Services.ServiceModels.Student
{
    /// <summary>
    /// Static sample records that drive the student screens while they are UI-only.
    /// Replace the members of this class with real service calls when the screens
    /// are connected to the database.
    /// </summary>
    public static class StudentSampleData
    {
        public static StudentSummaryViewModel Student { get; } = new StudentSummaryViewModel
        {
            FullName = "Alex Reyes",
            FirstName = "Alex",
            Initials = "AR",
            StudentNumber = "2024-01087",
            Email = "alex.reyes@example.edu",
            Phone = string.Empty,
            Program = "BS Computer Science",
            Role = "Student",
            AccountStatus = "Active"
        };

        public static int UnreadNotificationCount => Notifications.Count(n => !n.IsRead);

        public static IList<EventDetailViewModel> Events { get; } = new List<EventDetailViewModel>
        {
            new EventDetailViewModel
            {
                Id = 1,
                Title = "Campus innovation summit",
                CoverTitleLines = new[] { "Campus innovation", "summit" },
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Ongoing",
                Start = new DateTime(2026, 10, 10, 9, 0, 0),
                End = new DateTime(2026, 10, 10, 17, 0, 0),
                Venue = "University auditorium",
                AvailabilityText = "54 places left",
                CoverTone = "mint",
                Description = "A full day of talks, demos, and hallway conversations about what students are building on campus. Walk in with curiosity and walk out with new collaborators.",
                Registered = 66,
                Capacity = 120,
                PlacesAvailable = 54,
                RegistrationDeadline = "Oct 9, 2026, 6:00 PM PHT",
                RegistrationState = "Confirmed",
                Agenda = new List<string> { "09:00 · Opening keynote", "11:00 · Project showcase", "15:00 · Panel and closing" }
            },
            new EventDetailViewModel
            {
                Id = 2,
                Title = "Build your first web app",
                CoverTitleLines = new[] { "Build your first web", "app" },
                Organization = "Campus Computing Society",
                Category = "Tech",
                Status = "Published",
                Start = new DateTime(2026, 10, 14, 13, 0, 0),
                End = new DateTime(2026, 10, 14, 17, 0, 0),
                Venue = "Computer laboratory 2",
                AvailabilityText = "38 places left",
                CoverTone = "grey",
                Description = "Turn a small idea into a working web application. Join a practical afternoon of coding, peer feedback, and building with fellow students. Bring your laptop; all experience levels are welcome.",
                Registered = 42,
                Capacity = 80,
                PlacesAvailable = 38,
                RegistrationDeadline = "Oct 13, 2026, 6:00 PM PHT",
                RegistrationState = "Confirmed",
                Agenda = new List<string> { "13:00 · Getting started", "14:00 · Guided build", "16:00 · Share your project" }
            },
            new EventDetailViewModel
            {
                Id = 3,
                Title = "Creative campus: an arts evening",
                CoverTitleLines = new[] { "Creative campus: an arts", "evening" },
                Organization = "University Arts Collective",
                Category = "Cultural",
                Status = "Published",
                Start = new DateTime(2026, 10, 16, 17, 0, 0),
                End = new DateTime(2026, 10, 16, 20, 0, 0),
                Venue = "Student activity center",
                AvailabilityText = "Waitlist available",
                CoverTone = "mint",
                Description = "An evening of student art, music, and spoken word. Seats are limited, so a waitlist is open once the event is full.",
                Registered = 150,
                Capacity = 150,
                PlacesAvailable = 0,
                RegistrationDeadline = "Oct 15, 2026, 6:00 PM PHT",
                RegistrationState = "Waitlisted",
                Agenda = new List<string> { "17:00 · Doors open", "17:30 · Gallery walk", "19:00 · Live performances" }
            },
            new EventDetailViewModel
            {
                Id = 4,
                Title = "Research, one question at a time",
                CoverTitleLines = new[] { "Research, one", "question at a time" },
                Organization = "Campus Computing Society",
                Category = "Academic",
                Status = "Published",
                Start = new DateTime(2026, 10, 18, 10, 0, 0),
                End = new DateTime(2026, 10, 18, 12, 0, 0),
                Venue = "Learning commons",
                AvailabilityText = "74 places left",
                CoverTone = "grey",
                Description = "A relaxed session on turning a curious question into a research plan. Bring a topic you care about and leave with a first outline.",
                Registered = 26,
                Capacity = 100,
                PlacesAvailable = 74,
                RegistrationDeadline = "Oct 17, 2026, 6:00 PM PHT",
                RegistrationState = "None",
                Agenda = new List<string> { "10:00 · Choosing a question", "10:45 · Finding sources", "11:30 · Outline workshop" }
            },
            new EventDetailViewModel
            {
                Id = 5,
                Title = "Campus fun run",
                CoverTitleLines = new[] { "Campus fun run" },
                Organization = "Campus Athletics Club",
                Category = "Sports",
                Status = "Published",
                Start = new DateTime(2026, 10, 20, 6, 0, 0),
                End = new DateTime(2026, 10, 20, 9, 0, 0),
                Venue = "University oval",
                AvailabilityText = "167 places left",
                CoverTone = "mint",
                Description = "A friendly morning run around the campus oval. Walk, jog, or run at your own pace.",
                Registered = 33,
                Capacity = 200,
                PlacesAvailable = 167,
                RegistrationDeadline = "Oct 19, 2026, 6:00 PM PHT",
                RegistrationState = "None",
                Agenda = new List<string> { "06:00 · Warm-up", "06:30 · Fun run", "08:00 · Cool-down and refreshments" }
            }
        };

        public static EventDetailViewModel GetEvent(int id)
        {
            return Events.FirstOrDefault(e => e.Id == id) ?? Events[1];
        }

        public static IList<RegistrationItemViewModel> Registrations { get; } = new List<RegistrationItemViewModel>
        {
            new RegistrationItemViewModel { EventId = 1, Event = Events[0], RegistrationStatus = "Confirmed", AttendanceStatus = "Not checked in" },
            new RegistrationItemViewModel { EventId = 2, Event = Events[1], RegistrationStatus = "Confirmed", AttendanceStatus = "Not checked in" },
            new RegistrationItemViewModel { EventId = 3, Event = Events[2], RegistrationStatus = "Waitlisted", AttendanceStatus = "Not checked in" }
        };

        public static IList<NotificationItemViewModel> Notifications { get; } = new List<NotificationItemViewModel>
        {
            new NotificationItemViewModel
            {
                Id = 1, EventId = 1, IsRead = false,
                Title = "Your event is happening today",
                Message = "Campus innovation summit is ready for check-in. Bring your individual pass and show it to event staff at the venue.",
                Timestamp = "Oct 10, 2026, 8:00 AM PHT"
            },
            new NotificationItemViewModel
            {
                Id = 2, EventId = 2, IsRead = false,
                Title = "Your place is confirmed",
                Message = "You are registered for Build your first web app. Find your pass in My registrations.",
                Timestamp = "Oct 9, 2026, 2:00 PM PHT"
            },
            new NotificationItemViewModel
            {
                Id = 3, EventId = 3, IsRead = true,
                Title = "You joined the waitlist",
                Message = "Creative campus is full. Your registration is waitlisted; this does not reserve an admitted place.",
                Timestamp = "Oct 8, 2026, 10:00 AM PHT"
            }
        };
    }
}
