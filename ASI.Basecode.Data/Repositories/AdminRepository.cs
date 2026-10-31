using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class AdminRepository : BaseRepository, IAdminRepository
    {
        public AdminRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<User> GetUsers()
        {
            return this.GetDbSet<User>();
        }

        public IQueryable<Organization> GetOrganizations()
        {
            return this.GetDbSet<Organization>();
        }

        public IQueryable<OrganizationMember> GetOrganizationMembers()
        {
            return this.GetDbSet<OrganizationMember>().Include(m => m.Organization);
        }

        public IQueryable<Event> GetEvents()
        {
            return this.GetDbSet<Event>().Include(e => e.Organization).Include(e => e.EventRegistrations);
        }

        public IQueryable<EventRegistration> GetEventRegistrations()
        {
            return this.GetDbSet<EventRegistration>();
        }

        public IQueryable<Attendance> GetAttendances()
        {
            return this.GetDbSet<Attendance>();
        }

        public IQueryable<ActivityLog> GetActivityLogs()
        {
            return this.GetDbSet<ActivityLog>().Include(l => l.CreatedByNavigation);
        }

        public void AddUser(User user)
        {
            this.GetDbSet<User>().Add(user);
            UnitOfWork.SaveChanges();
        }

        public void UpdateUser(User user)
        {
            this.SetEntityState(user, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void UpdateOrganization(Organization organization)
        {
            this.SetEntityState(organization, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddOrganizationMember(OrganizationMember member)
        {
            this.GetDbSet<OrganizationMember>().Add(member);
            UnitOfWork.SaveChanges();
        }

        public void UpdateOrganizationMember(OrganizationMember member)
        {
            this.SetEntityState(member, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddActivityLog(ActivityLog log)
        {
            this.GetDbSet<ActivityLog>().Add(log);
            UnitOfWork.SaveChanges();
        }
    }
}
