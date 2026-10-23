using System;
using System.Collections.Generic;
using System.Globalization;

namespace ASI.Basecode.Services.ServiceModels.Student
{
    /// <summary>
    /// The signed-in student shown in the sidebar, top bar, pass and profile screens.
    /// </summary>
    public class StudentSummaryViewModel
    {
        public string FullName { get; set; }
        public string FirstName { get; set; }
        public string Initials { get; set; }
        public string StudentNumber { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Program { get; set; }
        public string Role { get; set; }
        public string AccountStatus { get; set; }
    }

    /// <summary>
    /// An event as shown on cards (Home, Browse events) and on the Event details screen.
    /// </summary>
    public class EventCardViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }

        /// <summary>Published or Ongoing.</summary>
        public string Status { get; set; }

        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Venue { get; set; }

        /// <summary>Text shown at the bottom-left of a card, e.g. "38 places left".</summary>
        public string AvailabilityText { get; set; }

        /// <summary>Cover colour tone: "mint" or "grey".</summary>
        public string CoverTone { get; set; }

        /// <summary>Optional explicit line breaks for the title shown on the cover.</summary>
        public string[] CoverTitleLines { get; set; }

        public string Month => Start.ToString("MMM", CultureInfo.InvariantCulture);
        public string Day => Start.Day.ToString(CultureInfo.InvariantCulture);

        /// <summary>e.g. "Oct 14, 2026 · 1:00 PM – 5:00 PM PHT".</summary>
        public string Schedule =>
            Start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            + " · " + Start.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " – " + End.ToString("h:mm tt", CultureInfo.InvariantCulture)
            + " PHT";
    }

    public class EventDetailViewModel : EventCardViewModel
    {
        public string Description { get; set; }
        public int Registered { get; set; }
        public int Capacity { get; set; }
        public int PlacesAvailable { get; set; }
        public string RegistrationDeadline { get; set; }

        /// <summary>Confirmed, Waitlisted or None.</summary>
        public string RegistrationState { get; set; }

        public IList<string> Agenda { get; set; } = new List<string>();
    }

    public class StudentDashboardViewModel
    {
        public StudentSummaryViewModel Student { get; set; }
        public EventCardViewModel NextEvent { get; set; }
        public int ConfirmedUpcoming { get; set; }
        public int Waitlisted { get; set; }
        public IList<EventCardViewModel> Upcoming { get; set; } = new List<EventCardViewModel>();
    }

    public class RegistrationItemViewModel
    {
        public int EventId { get; set; }
        public EventCardViewModel Event { get; set; }

        /// <summary>Confirmed or Waitlisted.</summary>
        public string RegistrationStatus { get; set; }

        /// <summary>e.g. "Not checked in".</summary>
        public string AttendanceStatus { get; set; }

        public bool CanViewPass => RegistrationStatus == "Confirmed";
    }

    public class PassViewModel
    {
        public EventCardViewModel Event { get; set; }
        public StudentSummaryViewModel Student { get; set; }
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }
    }

    public class ScanViewModel
    {
        public EventCardViewModel Event { get; set; }
        public StudentSummaryViewModel Student { get; set; }
    }

    public class NotificationItemViewModel
    {
        public int Id { get; set; }
        public int EventId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public string Timestamp { get; set; }
        public bool IsRead { get; set; }
    }

    public class ProfilePageViewModel
    {
        public StudentSummaryViewModel Student { get; set; }
    }
}
