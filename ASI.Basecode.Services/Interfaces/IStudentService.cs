using ASI.Basecode.Services.ServiceModels.Student;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>
    /// Everything the student workspace needs: browsing, registration, passes, check-in, notifications and profile.
    /// All methods work on the student's database id (dbo.users.id).
    /// </summary>
    public interface IStudentService
    {
        /// <summary>Finds a user id from a student number or email (the sign-in identifier).</summary>
        int? ResolveUserId(string identifier);

        ShellViewModel GetShell(int studentId);

        StudentDashboardViewModel GetDashboard(int studentId);

        EventListViewModel SearchEvents(int studentId, string search, string status, string category, string sort);

        /// <summary>Returns null when the event does not exist or is not visible to students.</summary>
        EventDetailViewModel GetEventDetail(int studentId, int eventId);

        ServiceResult Register(int studentId, int eventId);

        ServiceResult CancelRegistration(int studentId, int eventId);

        RegistrationListViewModel GetRegistrations(int studentId, string tab);

        /// <summary>Returns null when the student has no confirmed registration for the event.</summary>
        PassViewModel GetPass(int studentId, int eventId);

        ScanViewModel GetScan(int studentId, int eventId);

        CheckInResult CheckIn(int studentId, int eventId, string scannedCode);

        IList<NotificationItemViewModel> GetNotifications(int studentId);

        void MarkNotificationRead(int studentId, int notificationId);

        void MarkAllNotificationsRead(int studentId);

        ProfilePageViewModel GetProfile(int studentId);

        ServiceResult UpdateProfile(int studentId, ProfileFormModel form);

        ServiceResult ChangePassword(int studentId, ChangePasswordModel model);

        ServiceResult SetAvatar(int studentId, string avatarUrl);
    }
}
