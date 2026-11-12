using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace ASI.Basecode.Tests
{
    /// <summary>Minimal unit of work used by services that open a transaction.</summary>
    public class FakeUnitOfWork : IUnitOfWork
    {
        public DbContext Database => null;

        public void SaveChanges()
        {
        }

        public IUnitOfWorkTransaction BeginTransaction() => new FakeTransaction();

        private sealed class FakeTransaction : IUnitOfWorkTransaction
        {
            public void Commit()
            {
            }

            public void Dispose()
            {
            }
        }
    }

    /// <summary>In-memory event registration store with the same event/student uniqueness as the database.</summary>
    public class FakeEventRegistrationRepository : IEventRegistrationRepository
    {
        public List<EventRegistration> Registrations { get; } = new List<EventRegistration>();

        public IQueryable<EventRegistration> GetRegistrations() => Registrations.AsQueryable();

        public IQueryable<EventRegistration> GetRegistrationsLight() => Registrations.AsQueryable();

        public void Add(EventRegistration registration)
        {
            if (Registrations.Any(r => r.EventId == registration.EventId && r.StudentId == registration.StudentId))
            {
                throw new InvalidOperationException("UQ_event_student");
            }

            if (registration.Id == 0)
            {
                registration.Id = Registrations.Count == 0 ? 100 : Registrations.Max(r => r.Id) + 1;
            }

            Registrations.Add(registration);
        }

        public void Save()
        {
        }
    }

    /// <summary>
    /// In-memory attendance store. Add throws when a second row uses the same registration id,
    /// mirroring UQ_attendances_registration.
    /// </summary>
    public class FakeAttendanceRepository : IAttendanceRepository
    {
        private readonly IList<EventRegistration> _registrations;

        public FakeAttendanceRepository(IList<EventRegistration> registrations)
        {
            _registrations = registrations;
        }

        public List<Attendance> Attendances { get; } = new List<Attendance>();

        public IQueryable<Attendance> GetAttendances() => Attendances.AsQueryable();

        public void Add(Attendance attendance)
        {
            if (Attendances.Any(a => a.RegistrationId == attendance.RegistrationId))
            {
                throw new InvalidOperationException("UQ_attendances_registration");
            }

            if (attendance.Id == 0)
            {
                attendance.Id = Attendances.Count == 0 ? 500 : Attendances.Max(a => a.Id) + 1;
            }

            Attendances.Add(attendance);

            var registration = _registrations.FirstOrDefault(r => r.Id == attendance.RegistrationId);
            if (registration != null)
            {
                registration.Attendance = attendance;
            }
        }

        /// <summary>Creates a duplicate row without linking it to the registration, to simulate a race.</summary>
        public Attendance SeedUnlinkedDuplicate(int registrationId, int eventId, int studentId)
        {
            var attendance = new Attendance
            {
                Id = 900,
                RegistrationId = registrationId,
                EventId = eventId,
                StudentId = studentId,
                Status = "Present",
                AttendanceMethod = "Event_QR",
                CheckInTime = DateTime.Now
            };
            Attendances.Add(attendance);
            return attendance;
        }
    }

    public class FakeNotificationRepository : INotificationRepository
    {
        public List<Notification> Notifications { get; } = new List<Notification>();

        public IQueryable<Notification> GetNotifications() => Notifications.AsQueryable();

        public void Add(Notification notification)
        {
            if (notification.Id == 0)
            {
                notification.Id = Notifications.Count + 1;
            }
            Notifications.Add(notification);
        }

        public void Save()
        {
        }
    }
}
