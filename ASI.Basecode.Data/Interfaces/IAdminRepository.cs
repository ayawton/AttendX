using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    /// <summary>
    /// Data access used by the System Administration area (users, organizations, activity log, dashboard counts).
    /// Every Add/Update method saves immediately, like the other repositories.
    /// </summary>
    public interface IAdminRepository
    {
        IQueryable<User> GetUsers();
        IQueryable<Organization> GetOrganizations();
        IQueryable<OrganizationMember> GetOrganizationMembers();
        IQueryable<Event> GetEvents();
        IQueryable<EventRegistration> GetEventRegistrations();
        IQueryable<Attendance> GetAttendances();
        IQueryable<ActivityLog> GetActivityLogs();

        void AddUser(User user);
        void UpdateUser(User user);
        void UpdateOrganization(Organization organization);
        void AddOrganizationMember(OrganizationMember member);
        void UpdateOrganizationMember(OrganizationMember member);
        void AddActivityLog(ActivityLog log);
    }
}
