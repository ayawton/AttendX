using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    /// <summary>
    /// Read-only queries for the Reports &amp; Records module.
    /// Nothing in this repository writes to the database.
    /// </summary>
    public interface IReportRepository
    {
        /// <summary>Events with their Organization loaded.</summary>
        IQueryable<Event> GetEvents();

        /// <summary>Registrations with Student, Attendance and Event loaded.</summary>
        IQueryable<EventRegistration> GetRegistrations();

        IQueryable<Organization> GetOrganizations();

        IQueryable<OrganizationMember> GetOrganizationMembers();

        IQueryable<User> GetUsers();
    }
}
