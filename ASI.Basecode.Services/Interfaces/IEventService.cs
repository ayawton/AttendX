using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.ServiceModels.Student;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    public interface IEventService
    {
        IList<OrganizerEventViewModel> GetOrganizerEvents(string loginId, string orgNameFromSession, string search = null, string statusFilter = null);
        OrganizerEventViewModel GetOrganizerEvent(int? eventId, string loginId, string orgNameFromSession);
        IList<CheckInItemViewModel> GetLatestCheckIns(int eventId);
        int CreateEvent(OrganizerCreateEventViewModel model, string posterUrl, string loginId, string orgNameFromSession);
        OrganizerCreateEventViewModel GetEventForEdit(int eventId);
        void UpdateEvent(OrganizerCreateEventViewModel model, string newPosterUrl, string loginId);
        void UpdateEventStatus(int eventId, string newStatus, string cancellationReason = null);
        void CancelEvent(int eventId, string cancellationReason);
        IList<WalkInStudentViewModel> GetWalkInCandidateStudents(string search = null);
        void RegisterWalkInStudent(int eventId, string studentNumber);

        StudentSummaryViewModel GetStudentProfile(string studentNumber);
        IList<EventCardViewModel> GetStudentEvents(string search = null, string statusFilter = null, string category = null, string sort = null);
        EventDetailViewModel GetStudentEventDetail(int eventId, string studentNumber);
        string RegisterStudentForEvent(int eventId, string studentNumber);
        void CancelStudentRegistration(int eventId, string studentNumber);
        IList<RegistrationItemViewModel> GetStudentRegistrations(string studentNumber);
    }
}
