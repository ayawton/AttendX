using System;
using System.Collections.Generic;
using System.Globalization;

namespace ASI.Basecode.Services.ServiceModels.Student
{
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

    public class EventCardViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }
        public string Status { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Venue { get; set; }
        public string PosterUrl { get; set; }
        public string AvailabilityText { get; set; }
        public string CoverTone { get; set; }
        public string[] CoverTitleLines { get; set; }

        public string Month => Start.ToString("MMM", CultureInfo.InvariantCulture);
        public string Day => Start.Day.ToString(CultureInfo.InvariantCulture);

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
        public bool AllowWaitlist { get; set; }
        public bool IsRegistrationOpen { get; set; }
        public string CancellationReason { get; set; }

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
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }
        public string IndividualQrCode { get; set; }

        public bool CanViewPass => RegistrationStatus == "Confirmed" || RegistrationStatus == "Registered";
    }

    public class PassViewModel
    {
        public EventCardViewModel Event { get; set; }
        public StudentSummaryViewModel Student { get; set; }
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }
        public string IndividualQrCode { get; set; }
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
