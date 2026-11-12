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
