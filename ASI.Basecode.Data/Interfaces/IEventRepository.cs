using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IEventRepository
    {
        IQueryable<Event> GetEvents();
        IQueryable<Event> GetEventsWithOrganization();
        IQueryable<EventRegistration> GetEventRegistrations();
        IQueryable<Attendance> GetAttendances();
        IQueryable<AttendanceModificationLog> GetAttendanceModificationLogs();
        IQueryable<Organization> GetOrganizations();
        IQueryable<OrganizationMember> GetOrganizationMembers();
        IQueryable<User> GetUsers();
        Event GetEventById(int id);
        void AddEvent(Event ev);
        void UpdateEvent(Event ev);
        void AddEventRegistration(EventRegistration registration);
        void UpdateEventRegistration(EventRegistration registration);
        void AddAttendance(Attendance attendance);
        void AddAttendanceWithModificationLog(Attendance attendance, AttendanceModificationLog log);
        void UpdateAttendance(Attendance attendance);
        void AddAttendanceModificationLog(AttendanceModificationLog log);
        void SaveAttendanceChange(Attendance attendance, AttendanceModificationLog log);
        void AddNotification(Notification notification);
        void UpdateOrganization(Organization organization);
    }
}
