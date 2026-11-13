using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;

namespace ASI.Basecode.Tests
{
    /// <summary>
    /// Small in-memory stand-in for the event repository. It mirrors the EF relationship fixup that the
    /// real repository relies on (adding an attendance also sets the registration's Attendance property)
    /// so the service rules can be exercised without SQL Server.
    /// </summary>
    public class FakeEventRepository : IEventRepository
    {
        public List<Organization> Organizations { get; } = new List<Organization>();
        public List<OrganizationMember> OrganizationMembers { get; } = new List<OrganizationMember>();
        public List<User> Users { get; } = new List<User>();
        public List<Event> Events { get; } = new List<Event>();
        public List<EventRegistration> Registrations { get; } = new List<EventRegistration>();
        public List<Attendance> Attendances { get; } = new List<Attendance>();
        public List<AttendanceModificationLog> AttendanceModificationLogs { get; } = new List<AttendanceModificationLog>();
        public List<Notification> Notifications { get; } = new List<Notification>();

        public IQueryable<Event> GetEvents() => Events.AsQueryable();

        public IQueryable<Event> GetEventsWithOrganization() => Events.AsQueryable();

        public IQueryable<EventRegistration> GetEventRegistrations() => Registrations.AsQueryable();

        public IQueryable<Attendance> GetAttendances() => Attendances.AsQueryable();

        public IQueryable<AttendanceModificationLog> GetAttendanceModificationLogs() => AttendanceModificationLogs.AsQueryable();

        public IQueryable<Organization> GetOrganizations() => Organizations.AsQueryable();

        public IQueryable<OrganizationMember> GetOrganizationMembers() => OrganizationMembers.AsQueryable();

        public IQueryable<User> GetUsers() => Users.AsQueryable();

        public Event GetEventById(int id) => Events.FirstOrDefault(e => e.Id == id);

        public void AddEvent(Event ev) => Events.Add(ev);

        public void UpdateEvent(Event ev)
        {
            if (!Events.Contains(ev))
            {
                Events.Add(ev);
            }
        }

        public void AddEventRegistration(EventRegistration registration) => Registrations.Add(registration);

        public void UpdateEventRegistration(EventRegistration registration)
        {
            if (!Registrations.Contains(registration))
            {
                Registrations.Add(registration);
            }
        }

        public void AddAttendance(Attendance attendance)
        {
            AddAttendanceCore(attendance);
        }

        public void AddAttendanceWithModificationLog(Attendance attendance, AttendanceModificationLog log)
        {
            AddAttendanceCore(attendance);
            AddLogCore(log);
        }

        public void UpdateAttendance(Attendance attendance)
        {
            if (!Attendances.Contains(attendance))
            {
                Attendances.Add(attendance);
            }
        }

        public void AddAttendanceModificationLog(AttendanceModificationLog log)
        {
            AddLogCore(log);
        }

        public void SaveAttendanceChange(Attendance attendance, AttendanceModificationLog log)
        {
            UpdateAttendance(attendance);
            AddLogCore(log);
        }

        private void AddAttendanceCore(Attendance attendance)
        {
            Attendances.Add(attendance);

            var registration = Registrations.FirstOrDefault(r => r.Id == attendance.RegistrationId);
            if (registration != null)
            {
                registration.Attendance = attendance;
            }

            var ev = Events.FirstOrDefault(e => e.Id == attendance.EventId);
            if (ev != null)
            {
                ev.Attendances.Add(attendance);
            }
        }

        private void AddLogCore(AttendanceModificationLog log)
        {
            if (log.Attendance == null)
            {
                log.Attendance = Attendances.FirstOrDefault(a => a.Id == log.AttendanceId);
            }

            if (log.AttendanceId == 0 && log.Attendance != null)
            {
                log.AttendanceId = log.Attendance.Id;
            }

            if (log.CreatedBy.HasValue)
            {
                log.CreatedByNavigation = Users.FirstOrDefault(u => u.Id == log.CreatedBy.Value);
            }

            AttendanceModificationLogs.Add(log);
            log.Attendance?.AttendanceModificationLogs.Add(log);
        }

        public void AddNotification(Notification notification) => Notifications.Add(notification);

        public void UpdateOrganization(Organization organization)
        {
            if (!Organizations.Contains(organization))
            {
                Organizations.Add(organization);
            }
        }
    }
}
