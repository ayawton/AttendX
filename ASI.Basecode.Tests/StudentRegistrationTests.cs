using System;
using System.Linq;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    /// <summary>
    /// Covers registration validation, individual pass generation, waitlisting, and duplicate
    /// prevention at the service level. Attendance itself is recorded only when an organizer scans
    /// the student's pass.
    /// </summary>
    public class StudentRegistrationTests
    {
        [Fact]
        public void Register_RejectsRegistrationAfterDeadline()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 6, 8, 0, 0),
                eventStatus: "Registration Open",
                includeRegistration: false);

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.False(result.Success);
            Assert.Equal("Closed", result.Code);
            Assert.Contains("deadline", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Register_RejectsDraftEvent()
        {
            var scenario = CreateScenario(eventStatus: "Draft", includeRegistration: false);

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.False(result.Success);
            Assert.Equal("Closed", result.Code);
        }

        [Fact]
        public void Register_RejectsDuplicateActiveRegistration()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open");

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.False(result.Success);
            Assert.Equal("AlreadyRegistered", result.Code);
            Assert.Single(scenario.Registrations.Registrations);
        }

        [Fact]
        public void Register_RejectsInactiveStudent()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open",
                includeRegistration: false);
            scenario.Student.Status = "Inactive";

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.False(result.Success);
            Assert.Contains("not active", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Register_WhenCapacityIsFullAndWaitlistDisabled_IsRejected()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open");
            scenario.Event.Capacity = 1;
            scenario.Event.AllowWaitlist = false;

            var result = scenario.Service.Register(scenario.OtherStudent.Id, scenario.Event.Id);

            Assert.False(result.Success);
            Assert.Contains("capacity", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Register_WhenCapacityIsFullAndWaitlistEnabled_CreatesWaitlistedRegistration()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open");
            scenario.Event.Capacity = 1;
            scenario.Event.AllowWaitlist = true;

            var result = scenario.Service.Register(scenario.OtherStudent.Id, scenario.Event.Id);

            Assert.True(result.Success);
            Assert.Equal("Waitlisted", result.Code);

            var registration = scenario.Registrations.Registrations.Single(r => r.StudentId == scenario.OtherStudent.Id);
            Assert.Equal("Waitlisted", registration.Status);
            Assert.Matches("^AXP-10-3-[0-9A-F]{12}$", registration.IndividualQrCode);
            Assert.Single(scenario.Notifications.Notifications);
        }

        [Fact]
        public void Register_CreatesIndividualPassAndNotification()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open",
                includeRegistration: false);

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.True(result.Success);
            Assert.Equal("Registered", result.Code);

            var registration = Assert.Single(scenario.Registrations.Registrations);
            Assert.Equal(scenario.Student.Id, registration.StudentId);
            Assert.Equal("Registered", registration.Status);
            Assert.Matches("^AXP-10-2-[0-9A-F]{12}$", registration.IndividualQrCode);
            Assert.Single(scenario.Notifications.Notifications);
        }

        [Fact]
        public void Register_ReactivatesCancelledRegistrationInsteadOfCreatingADuplicate()
        {
            var scenario = CreateScenario(
                now: new DateTime(2026, 11, 5, 12, 0, 0),
                eventStatus: "Registration Open",
                registrationStatus: "Cancelled");
            scenario.Registration.CancelledAt = new DateTime(2026, 11, 1, 10, 0, 0);
            scenario.Registration.CancellationReason = "Cancelled by student";
            var passBefore = scenario.Registration.IndividualQrCode;

            var result = scenario.Service.Register(scenario.Student.Id, scenario.Event.Id);

            Assert.True(result.Success);
            var registration = Assert.Single(scenario.Registrations.Registrations);
            Assert.Equal(scenario.Registration.Id, registration.Id);
            Assert.Equal("Registered", registration.Status);
            Assert.Null(registration.CancelledAt);
            Assert.Null(registration.CancellationReason);
            Assert.Equal(passBefore, registration.IndividualQrCode);
        }

        private static StudentScenario CreateScenario(
            DateTime? now = null,
            string eventStatus = "Ongoing",
            string registrationStatus = "Registered",
            bool includeRegistration = true)
        {
            var clock = now ?? new DateTime(2026, 11, 6, 9, 5, 0);
            var users = new FakeUserRepository();
            var events = new FakeEventRepository();
            var registrations = new FakeEventRegistrationRepository();
            var notifications = new FakeNotificationRepository();

            var org = new Organization
            {
                Id = 1,
                OrganizationId = "ORG-1",
                Name = "Test Organization",
                Status = "Active"
            };
            var student = new User
            {
                Id = 2,
                UserId = "Student",
                StudentNumber = "2026-0001",
                FirstName = "Ana",
                LastName = "Cruz",
                Email = "ana.cruz@attendx.test",
                Program = "BS Computer Science",
                Status = "Active"
            };
            var otherStudent = new User
            {
                Id = 3,
                UserId = "Student",
                StudentNumber = "2026-0002",
                FirstName = "Ben",
                LastName = "Santos",
                Email = "ben.santos@attendx.test",
                Program = "BS Computer Science",
                Status = "Active"
            };

            users.Users.Add(student);
            users.Users.Add(otherStudent);
            events.Organizations.Add(org);

            var ev = new Event
            {
                Id = 10,
                OrganizationId = 1,
                Organization = org,
                Title = "Registration Test Event",
                Description = "Event used by the registration tests.",
                Category = "Academic",
                Venue = "Main Hall",
                Status = eventStatus,
                StartTime = new DateTime(2026, 11, 6, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 6, 17, 0, 0),
                RegistrationDeadline = new DateTime(2026, 11, 5, 18, 0, 0),
                Capacity = 10
            };
            events.Events.Add(ev);

            EventRegistration registration = null;
            if (includeRegistration)
            {
                registration = new EventRegistration
                {
                    Id = 100,
                    EventId = ev.Id,
                    Event = ev,
                    StudentId = student.Id,
                    Student = student,
                    IndividualQrCode = "AXP-10-2-ABCDEF012345",
                    Status = registrationStatus,
                    CreatedTime = new DateTime(2026, 11, 1, 9, 0, 0),
                    UpdatedTime = new DateTime(2026, 11, 1, 9, 0, 0)
                };
                ev.EventRegistrations.Add(registration);
                registrations.Registrations.Add(registration);
            }

            var service = new StudentService(
                new FakeUnitOfWork(),
                users,
                events,
                registrations,
                notifications)
            {
                Clock = () => clock
            };

            return new StudentScenario
            {
                Now = clock,
                Event = ev,
                Student = student,
                OtherStudent = otherStudent,
                Registration = registration,
                Registrations = registrations,
                Notifications = notifications,
                Service = service
            };
        }

        private sealed class StudentScenario
        {
            public DateTime Now { get; set; }
            public Event Event { get; set; }
            public User Student { get; set; }
            public User OtherStudent { get; set; }
            public EventRegistration Registration { get; set; }
            public FakeEventRegistrationRepository Registrations { get; set; }
            public FakeNotificationRepository Notifications { get; set; }
            public StudentService Service { get; set; }
        }
    }
}
