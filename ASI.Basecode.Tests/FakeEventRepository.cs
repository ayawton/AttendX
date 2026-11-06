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
        public List<Notification> Notifications { get; } = new List<Notification>();

        public IQueryable<Event> GetEvents() => Events.AsQueryable();

        public IQueryable<EventRegistration> GetEventRegistrations() => Registrations.AsQueryable();

        public IQueryable<Attendance> GetAttendances() => Attendances.AsQueryable();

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

        public void UpdateAttendance(Attendance attendance)
        {
            if (!Attendances.Contains(attendance))
            {
                Attendances.Add(attendance);
            }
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
