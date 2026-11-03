using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IEventRepository
    {
        IQueryable<Event> GetEvents();
        IQueryable<EventRegistration> GetEventRegistrations();
        IQueryable<Attendance> GetAttendances();
        IQueryable<Organization> GetOrganizations();
        IQueryable<OrganizationMember> GetOrganizationMembers();
        IQueryable<User> GetUsers();
        Event GetEventById(int id);
        void AddEvent(Event ev);
        void UpdateEvent(Event ev);
        void AddEventRegistration(EventRegistration registration);
        void UpdateEventRegistration(EventRegistration registration);
        void AddAttendance(Attendance attendance);
        void UpdateAttendance(Attendance attendance);
        void AddNotification(Notification notification);
        void UpdateOrganization(Organization organization);
    }
}
