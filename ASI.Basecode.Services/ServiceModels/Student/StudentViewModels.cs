using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace ASI.Basecode.Services.ServiceModels.Student
{
    /// <summary>
    /// Small summary of the signed-in student shown in the sidebar and top bar of every student screen.
    /// </summary>
    public class ShellViewModel
    {
        public string FullName { get; set; }
        public string Initials { get; set; }
        public string Role { get; set; }
        public string AvatarUrl { get; set; }
        public int UnreadNotifications { get; set; }
    }

    /// <summary>
    /// The signed-in student shown in the pass and profile screens.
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
        public string AvatarUrl { get; set; }
    }

    /// <summary>
    /// An event as shown on cards (Home, Browse events) and on the Event details screen.
    /// </summary>
    public class EventCardViewModel
    {
        /// <summary>Poster/banner image URL set by the organizer (optional).</summary>
        public string PosterUrl { get; set; }

        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }

        /// <summary>Effective status: Published, Registration Open, Registration Closed, Ongoing, Completed or Cancelled.</summary>
        public string Status { get; set; }

        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Venue { get; set; }

        /// <summary>Text shown at the bottom-left of a card, e.g. "38 places left".</summary>
        public string AvailabilityText { get; set; }

        /// <summary>Cover colour tone: "mint" or "grey".</summary>
        public string CoverTone { get; set; }

        /// <summary>Line breaks for the title shown on the cover.</summary>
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
        public bool AllowWaitlist { get; set; }
        public bool IsRegistrationOpen { get; set; }
        public string CancellationReason { get; set; }

        public string Description { get; set; }
        public int Registered { get; set; }
        public int Capacity { get; set; }
        public int PlacesAvailable { get; set; }
        public string RegistrationDeadline { get; set; }

        /// <summary>Confirmed, Waitlisted or None.</summary>
        public string RegistrationState { get; set; }

        public IList<string> Agenda { get; set; } = new List<string>();

        /// <summary>True when the student may register (or join the waitlist) right now.</summary>
        public bool CanRegister { get; set; }

        /// <summary>"Register for this event" or "Join the waitlist" when the event is full.</summary>
        public string RegisterLabel { get; set; }

        /// <summary>Why registration is unavailable (shown instead of the register button).</summary>
        public string RegistrationNotice { get; set; }

        /// <summary>True when the student can cancel the registration they already hold.</summary>
        public bool CanCancel { get; set; }
    }

    public class EventListViewModel
    {
        public IList<EventCardViewModel> Items { get; set; } = new List<EventCardViewModel>();
        public string Search { get; set; }
        public string Status { get; set; }
        public string Sort { get; set; }
        public string Category { get; set; }
    }

    public class StudentDashboardViewModel
    {
        public StudentSummaryViewModel Student { get; set; }

        /// <summary>The student's soonest confirmed event, or null when they have none.</summary>
        public EventCardViewModel NextEvent { get; set; }

        /// <summary>A confirmed event that is ongoing and not yet checked in, or null.</summary>
        public EventCardViewModel CheckInEvent { get; set; }

        public int ConfirmedUpcoming { get; set; }
        public int Waitlisted { get; set; }
        public IList<EventCardViewModel> Upcoming { get; set; } = new List<EventCardViewModel>();
    }

    public class RegistrationItemViewModel
    {
        public string IndividualQrCode { get; set; }

        public int EventId { get; set; }
        public EventCardViewModel Event { get; set; }

        /// <summary>Confirmed, Waitlisted or Cancelled.</summary>
        public string RegistrationStatus { get; set; }

        /// <summary>e.g. "Not checked in", "Present", "Late".</summary>
        public string AttendanceStatus { get; set; }

        public bool CanViewPass => RegistrationStatus == "Confirmed" && !Event.IsFinished();

        public bool CanCancel { get; set; }

        /// <summary>"Cancel registration" or "Leave waitlist".</summary>
        public string CancelLabel { get; set; }
    }

    public class RegistrationListViewModel
    {
        public IList<RegistrationItemViewModel> Items { get; set; } = new List<RegistrationItemViewModel>();

        /// <summary>upcoming, past or all.</summary>
        public string Tab { get; set; }
    }

    public class PassViewModel
    {
        public string IndividualQrCode { get; set; }

        public EventCardViewModel Event { get; set; }
        public StudentSummaryViewModel Student { get; set; }
        public string RegistrationStatus { get; set; }
        public string AttendanceStatus { get; set; }

        /// <summary>The unique value encoded in the pass QR code.</summary>
        public string QrValue { get; set; }
    }

    public class ScanViewModel
    {
        public EventCardViewModel Event { get; set; }
        public StudentSummaryViewModel Student { get; set; }

        /// <summary>Ready, NotRegistered, NotStarted, Ended or CheckedIn.</summary>
        public string State { get; set; }

        /// <summary>Message shown in the status box under the camera.</summary>
        public string StateMessage { get; set; }
    }

    public class NotificationItemViewModel
    {
        public int Id { get; set; }
        public int? EventId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public string Timestamp { get; set; }
        public bool IsRead { get; set; }
    }

    public class ProfileFormModel
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [StringLength(200, ErrorMessage = "Full name is too long.")]
        [Display(Name = "Full name")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Please enter your email address.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email address is too long.")]
        public string Email { get; set; }

        [RegularExpression(@"^[0-9+()\-\s]{7,20}$", ErrorMessage = "Use 7 to 20 digits, spaces, +, ( ) or -.")]
        public string Phone { get; set; }

        [Required(ErrorMessage = "Please enter your academic program.")]
        [StringLength(100, ErrorMessage = "Academic program is too long.")]
        public string Program { get; set; }
    }

    public class ChangePasswordModel
    {
        [Required(ErrorMessage = "Enter your current password.")]
        public string CurrentPassword { get; set; }

        [Required(ErrorMessage = "Enter a new password.")]
        [MinLength(8, ErrorMessage = "Use at least 8 characters.")]
        public string NewPassword { get; set; }

        [Required(ErrorMessage = "Confirm your new password.")]
        public string ConfirmPassword { get; set; }
    }

    public class ProfilePageViewModel
    {
        public StudentSummaryViewModel Student { get; set; }
        public ProfileFormModel Form { get; set; } = new ProfileFormModel();
        public ChangePasswordModel Password { get; set; } = new ChangePasswordModel();
    }

    /// <summary>Outcome of an action such as register, cancel or save profile.</summary>
    public class ServiceResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }

        /// <summary>Machine-readable reason, e.g. Waitlisted, AlreadyCheckedIn, InvalidCode.</summary>
        public string Code { get; set; }

        /// <summary>Field name to message, used to show validation errors next to inputs.</summary>
        public IDictionary<string, string> Errors { get; set; } = new Dictionary<string, string>();

        public static ServiceResult Ok(string message, string code = null) =>
            new ServiceResult { Success = true, Message = message, Code = code };

        public static ServiceResult Fail(string message, string code = null) =>
            new ServiceResult { Success = false, Message = message, Code = code };
    }

    public class CheckInResult : ServiceResult
    {
        /// <summary>Present or Late.</summary>
        public string AttendanceStatus { get; set; }

        public string CheckedInAt { get; set; }
    }

    internal static class EventCardExtensions
    {
        public static bool IsFinished(this EventCardViewModel e) => e.Status == "Completed" || e.Status == "Cancelled";
    }
}
