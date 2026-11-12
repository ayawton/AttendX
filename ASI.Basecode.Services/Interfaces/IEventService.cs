using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.ServiceModels.Student;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    public interface IEventService
    {
        IList<OrganizerEventViewModel> GetOrganizerEvents(string loginId, string orgNameFromSession, string search = null, string statusFilter = null);
        OrganizerEventViewModel GetOrganizerEvent(int? eventId, string loginId, string orgNameFromSession);
        OrganizerEventDashboardViewModel GetEventDashboard(int? eventId, string loginId, string orgNameFromSession);
        IList<CheckInItemViewModel> GetLatestCheckIns(int eventId);
        IList<CheckInItemViewModel> GetRecentCheckIns(int eventId, int take = 6);
        int CreateEvent(OrganizerCreateEventViewModel model, string posterUrl, string loginId, string orgNameFromSession);
        OrganizerCreateEventViewModel GetEventForEdit(int eventId, string loginId, string orgNameFromSession);
        void UpdateEvent(OrganizerCreateEventViewModel model, string newPosterUrl, string loginId, string orgNameFromSession);
        void UpdateEventStatus(int eventId, string newStatus, string loginId, string orgNameFromSession, string cancellationReason = null);
        void CancelEvent(int eventId, string cancellationReason, string loginId, string orgNameFromSession);
        IList<WalkInStudentViewModel> GetWalkInCandidateStudents(string search = null);
        void RegisterWalkInStudent(int eventId, string studentNumber, string loginId, string orgNameFromSession);

        // Participant Management (Organization Domain)
        IList<ParticipantItemViewModel> GetEventParticipants(int eventId, string loginId, string orgNameFromSession, string search = null, string statusFilter = null, string attendanceFilter = null);
        IList<AttendanceHistoryEntryViewModel> GetOrganizationAttendanceHistory(int? eventId, string loginId, string orgNameFromSession, string search = null);
        void CancelParticipantRegistrationByOrganizer(int registrationId, string cancellationReason, string loginId, string orgNameFromSession);
        void RecordManualAttendance(int registrationId, string attendanceStatus, string notes, string reason, string loginId, string orgNameFromSession);

        // QR check-in
        OrganizerEventViewModel GetEventQr(int? eventId, string loginId, string orgNameFromSession);
        OrganizerScanPassViewModel GetScanPassPage(int? eventId, string loginId, string orgNameFromSession);
        OrganizerCheckInResultViewModel CheckInPass(int eventId, string scannedCode, string loginId, string orgNameFromSession);
        string RegenerateEventQr(int eventId, string loginId, string orgNameFromSession);

        // Organization Profile, Staff & Members
        OrganizationProfileViewModel GetOrganizationProfile(string loginId, string orgNameFromSession);
        void UpdateOrganizationProfile(OrganizationProfileViewModel model, string loginId, string orgNameFromSession);
        OrganizerSummaryViewModel GetOrganizerSummary(string loginId, string orgNameFromSession);
        IList<OrganizationMemberItemViewModel> GetOrganizationMembersList(string loginId, string orgNameFromSession);

        StudentSummaryViewModel GetStudentProfile(string studentNumber);
        IList<EventCardViewModel> GetStudentEvents(string search = null, string statusFilter = null, string category = null, string sort = null);
        EventDetailViewModel GetStudentEventDetail(int eventId, string studentNumber);
        string RegisterStudentForEvent(int eventId, string studentNumber);
        void CancelStudentRegistration(int eventId, string studentNumber);
        IList<RegistrationItemViewModel> GetStudentRegistrations(string studentNumber);
    }
}
