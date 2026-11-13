using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class EventRepository : BaseRepository, IEventRepository
    {
        public EventRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        /// <summary>
        /// Events with their organization, registrations and attendances.
        /// Two collections are included, so the query is split: one query per collection instead of a single
        /// join that repeats every event once per (registration x attendance) pair.
        /// </summary>
        public IQueryable<Event> GetEvents()
        {
            return this.GetDbSet<Event>()
                .Include(e => e.Organization)
                .Include(e => e.EventRegistrations)
                .Include(e => e.Attendances)
                .AsSplitQuery();
        }

        /// <summary>
        /// Events with their organization only. Use this when you only need the event itself
        /// (counts are taken with a separate grouped query), so no registration or attendance rows are loaded.
        /// </summary>
        public IQueryable<Event> GetEventsWithOrganization()
        {
            return this.GetDbSet<Event>()
                .Include(e => e.Organization);
        }

        public IQueryable<EventRegistration> GetEventRegistrations()
        {
            return this.GetDbSet<EventRegistration>()
                .Include(r => r.Event)
                .ThenInclude(e => e.Organization)
                .Include(r => r.Student)
                .Include(r => r.Attendance)
                .ThenInclude(a => a.AttendanceModificationLogs)
                .ThenInclude(l => l.CreatedByNavigation);
        }

        public IQueryable<Attendance> GetAttendances()
        {
            return this.GetDbSet<Attendance>()
                .Include(a => a.Student)
                .Include(a => a.Event)
                .Include(a => a.AttendanceModificationLogs)
                .ThenInclude(l => l.CreatedByNavigation);
        }

        public IQueryable<AttendanceModificationLog> GetAttendanceModificationLogs()
        {
            return this.GetDbSet<AttendanceModificationLog>()
                .Include(l => l.CreatedByNavigation)
                .Include(l => l.Attendance);
        }

        public IQueryable<Organization> GetOrganizations()
        {
            return this.GetDbSet<Organization>();
        }

        public IQueryable<OrganizationMember> GetOrganizationMembers()
        {
            return this.GetDbSet<OrganizationMember>()
                .Include(m => m.User)
                .Include(m => m.Organization);
        }

        public IQueryable<User> GetUsers()
        {
            return this.GetDbSet<User>();
        }

        public Event GetEventById(int id)
        {
            return this.GetDbSet<Event>()
                .Include(e => e.Organization)
                .Include(e => e.EventRegistrations)
                .Include(e => e.Attendances)
                .FirstOrDefault(e => e.Id == id);
        }

        public void AddEvent(Event ev)
        {
            this.GetDbSet<Event>().Add(ev);
            UnitOfWork.SaveChanges();
        }

        public void UpdateEvent(Event ev)
        {
            this.SetEntityState(ev, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddEventRegistration(EventRegistration registration)
        {
            this.GetDbSet<EventRegistration>().Add(registration);
            UnitOfWork.SaveChanges();
        }

        public void UpdateEventRegistration(EventRegistration registration)
        {
            this.SetEntityState(registration, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddAttendance(Attendance attendance)
        {
            this.GetDbSet<Attendance>().Add(attendance);
            UnitOfWork.SaveChanges();
        }

        public void AddAttendanceWithModificationLog(Attendance attendance, AttendanceModificationLog log)
        {
            this.GetDbSet<Attendance>().Add(attendance);
            log.Attendance = attendance;
            this.GetDbSet<AttendanceModificationLog>().Add(log);
            UnitOfWork.SaveChanges();
        }

        public void UpdateAttendance(Attendance attendance)
        {
            this.SetEntityState(attendance, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddAttendanceModificationLog(AttendanceModificationLog log)
        {
            this.GetDbSet<AttendanceModificationLog>().Add(log);
            UnitOfWork.SaveChanges();
        }

        /// <summary>
        /// Applies an attendance correction and writes its audit row in one transaction,
        /// so history can never be lost if the second save fails.
        /// </summary>
        public void SaveAttendanceChange(Attendance attendance, AttendanceModificationLog log)
        {
            this.SetEntityState(attendance, EntityState.Modified);
            log.AttendanceId = attendance.Id;
            this.GetDbSet<AttendanceModificationLog>().Add(log);
            UnitOfWork.SaveChanges();
        }

        public void AddNotification(Notification notification)
        {
            this.GetDbSet<Notification>().Add(notification);
            UnitOfWork.SaveChanges();
        }

        public void UpdateOrganization(Organization organization)
        {
            this.SetEntityState(organization, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }
    }
}
