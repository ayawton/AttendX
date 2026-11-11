using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    /// <summary>
    /// Read-only queries for the Reports &amp; Records module.
    /// AsNoTracking() is used because reports never change data, which also makes the queries faster.
    /// </summary>
    public class ReportRepository : BaseRepository, IReportRepository
    {
        public ReportRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<Event> GetEvents()
        {
            return this.GetDbSet<Event>()
                .AsNoTracking()
                .Include(e => e.Organization);
        }

        public IQueryable<EventRegistration> GetRegistrations()
        {
            return this.GetDbSet<EventRegistration>()
                .AsNoTracking()
                .Include(r => r.Student)
                .Include(r => r.Attendance)
                .Include(r => r.Event);
        }

        public IQueryable<Organization> GetOrganizations()
        {
            return this.GetDbSet<Organization>().AsNoTracking();
        }

        public IQueryable<OrganizationMember> GetOrganizationMembers()
        {
            return this.GetDbSet<OrganizationMember>().AsNoTracking();
        }

        public IQueryable<User> GetUsers()
        {
            return this.GetDbSet<User>().AsNoTracking();
        }
    }
}
