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
            // Organization only: registration counts are taken in SQL (a subquery or a grouped query),
            // so the registrations themselves are never loaded.
            return this.GetDbSet<Event>().Include(e => e.Organization);
        }

        public IQueryable<EventRegistration> GetEventRegistrations()
        {
            return this.GetDbSet<EventRegistration>();
        }

        public IQueryable<Attendance> GetAttendances()
        {
            return this.GetDbSet<Attendance>();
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

        public void DeleteUser(User user)
        {
            var id = user.Id;

            var attendanceIds = this.GetDbSet<Attendance>()
                .Where(a => a.StudentId == id)
                .Select(a => a.Id)
                .ToList();

            if (attendanceIds.Count > 0)
            {
                var modLogs = this.GetDbSet<AttendanceModificationLog>()
                    .Where(l => attendanceIds.Contains(l.AttendanceId))
                    .ToList();
                if (modLogs.Count > 0) this.GetDbSet<AttendanceModificationLog>().RemoveRange(modLogs);

                var attendances = this.GetDbSet<Attendance>()
                    .Where(a => a.StudentId == id)
                    .ToList();
                if (attendances.Count > 0) this.GetDbSet<Attendance>().RemoveRange(attendances);
            }

            var registrations = this.GetDbSet<EventRegistration>()
                .Where(r => r.StudentId == id)
                .ToList();
            if (registrations.Count > 0) this.GetDbSet<EventRegistration>().RemoveRange(registrations);

            var memberships = this.GetDbSet<OrganizationMember>()
                .Where(m => m.UserId == id)
                .ToList();
            if (memberships.Count > 0) this.GetDbSet<OrganizationMember>().RemoveRange(memberships);

            var notifications = this.GetDbSet<Notification>()
                .Where(n => n.UserId == id)
                .ToList();
            if (notifications.Count > 0) this.GetDbSet<Notification>().RemoveRange(notifications);

            var securityAnswers = this.GetDbSet<AccountSecurityAnswer>()
                .Where(a => a.UserId == id)
                .ToList();
            if (securityAnswers.Count > 0) this.GetDbSet<AccountSecurityAnswer>().RemoveRange(securityAnswers);

            var resetRequests = this.GetDbSet<PasswordResetRequest>()
                .Where(r => r.UserId == id)
                .ToList();
            if (resetRequests.Count > 0) this.GetDbSet<PasswordResetRequest>().RemoveRange(resetRequests);

            foreach (var r in this.GetDbSet<PasswordResetRequest>().Where(r => r.ReviewedBy == id).ToList()) r.ReviewedBy = null;
            foreach (var l in this.GetDbSet<ActivityLog>().Where(l => l.CreatedBy == id || l.UpdatedBy == id).ToList())
            {
                if (l.CreatedBy == id) l.CreatedBy = null;
                if (l.UpdatedBy == id) l.UpdatedBy = null;
            }
            foreach (var e in this.GetDbSet<Event>().Where(e => e.CreatedBy == id || e.UpdatedBy == id).ToList())
            {
                if (e.CreatedBy == id) e.CreatedBy = null;
                if (e.UpdatedBy == id) e.UpdatedBy = null;
            }
            foreach (var o in this.GetDbSet<Organization>().Where(o => o.CreatedBy == id || o.UpdatedBy == id).ToList())
            {
                if (o.CreatedBy == id) o.CreatedBy = null;
                if (o.UpdatedBy == id) o.UpdatedBy = null;
            }
            foreach (var m in this.GetDbSet<OrganizationMember>().Where(m => m.CreatedBy == id || m.UpdatedBy == id).ToList())
            {
                if (m.CreatedBy == id) m.CreatedBy = null;
                if (m.UpdatedBy == id) m.UpdatedBy = null;
            }
            foreach (var r in this.GetDbSet<EventRegistration>().Where(r => r.CreatedBy == id || r.UpdatedBy == id).ToList())
            {
                if (r.CreatedBy == id) r.CreatedBy = null;
                if (r.UpdatedBy == id) r.UpdatedBy = null;
            }
            foreach (var a in this.GetDbSet<Attendance>().Where(a => a.CreatedBy == id || a.UpdatedBy == id).ToList())
            {
                if (a.CreatedBy == id) a.CreatedBy = null;
                if (a.UpdatedBy == id) a.UpdatedBy = null;
            }
            foreach (var l in this.GetDbSet<AttendanceModificationLog>().Where(l => l.CreatedBy == id || l.UpdatedBy == id).ToList())
            {
                if (l.CreatedBy == id) l.CreatedBy = null;
                if (l.UpdatedBy == id) l.UpdatedBy = null;
            }
            foreach (var u in this.GetDbSet<User>().Where(u => u.CreatedBy == id || u.UpdatedBy == id).ToList())
            {
                if (u.CreatedBy == id) u.CreatedBy = null;
                if (u.UpdatedBy == id) u.UpdatedBy = null;
            }

            this.GetDbSet<User>().Remove(user);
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

    }
}
