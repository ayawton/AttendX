using System;
using System.Linq;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class EventServiceDashboardTests
    {
        [Fact]
        public void GetEventDashboard_ComposesRegistrationSummary()
        {
            var scenario = CreateScenario();

            AddRegistration(scenario, 101, "Registered", "Ana", "Cruz", "2026-0001");
            AddRegistration(scenario, 102, "Registered", "Ben", "Santos", "2026-0002");
            AddRegistration(scenario, 103, "Registered", "Cara", "Reyes", "2026-0003");
            AddRegistration(scenario, 104, "Confirmed", "Dino", "Lim", "2026-0004");
            AddRegistration(scenario, 105, "Registered", "Ella", "Garcia", "2026-0005");
            AddRegistration(scenario, 106, "Waitlisted", "Faye", "Mendoza", "2026-0006");
            AddRegistration(scenario, 107, "Cancelled", "Gio", "Torres", "2026-0007");

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.NotNull(dashboard);
            Assert.True(dashboard.HasEvents);
            Assert.Equal(10, dashboard.CurrentEvent.Id);
            Assert.Equal(5, dashboard.Registration.ConfirmedCount);
            Assert.Equal(1, dashboard.Registration.WaitlistedCount);
            Assert.Equal(1, dashboard.Registration.CancelledCount);
            Assert.Equal(8, dashboard.Registration.Capacity);
            Assert.Equal(3, dashboard.Registration.RemainingSeats);
            Assert.Equal(62, dashboard.Registration.CapacityUtilizationPercent);
            Assert.True(dashboard.Registration.IsRegistrationOpen);
            Assert.True(dashboard.Registration.WaitlistEnabled);
            Assert.Contains("Nov 7, 2026", dashboard.Registration.RegistrationDeadlineText);
        }

        [Fact]
        public void GetEventDashboard_ComposesAttendanceSummaryForConfirmedRegistrations()
        {
            var scenario = CreateScenario(
                status: "Ongoing",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 9, 30, 0));

            var present = AddRegistration(scenario, 101, "Registered", "Ana", "Cruz", "2026-0001");
            AddAttendance(scenario, present, new DateTime(2026, 11, 7, 9, 5, 0), "Present");

            var late = AddRegistration(scenario, 102, "Registered", "Ben", "Santos", "2026-0002");
            AddAttendance(scenario, late, new DateTime(2026, 11, 7, 9, 25, 0), "Late");

            var excused = AddRegistration(scenario, 103, "Registered", "Cara", "Reyes", "2026-0003");
            AddAttendance(scenario, excused, new DateTime(2026, 11, 7, 9, 6, 0), "Excused");

            var absent = AddRegistration(scenario, 104, "Registered", "Dino", "Lim", "2026-0004");
            AddAttendance(scenario, absent, new DateTime(2026, 11, 7, 9, 7, 0), "Absent", "Manual");

            AddRegistration(scenario, 105, "Registered", "Ella", "Garcia", "2026-0005");

            var waitlisted = AddRegistration(scenario, 106, "Waitlisted", "Faye", "Mendoza", "2026-0006");
            AddAttendance(scenario, waitlisted, new DateTime(2026, 11, 7, 9, 8, 0), "Present");

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.Equal(5, dashboard.Attendance.ExpectedCount);
            Assert.Equal(1, dashboard.Attendance.PresentCount);
            Assert.Equal(1, dashboard.Attendance.LateCount);
            Assert.Equal(1, dashboard.Attendance.ExcusedCount);
            Assert.Equal(1, dashboard.Attendance.AbsentCount);
            Assert.Equal(1, dashboard.Attendance.NotCheckedInCount);
            Assert.Equal(2, dashboard.Attendance.CheckedInCount);
            Assert.Equal(40, dashboard.Attendance.CheckInRatePercent);
            Assert.False(dashboard.Attendance.IsFinalized);
        }

        [Fact]
        public void GetEventDashboard_CompletedEvent_MarksUnrecordedRegistrationsAbsent()
        {
            var scenario = CreateScenario(
                status: "Completed",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 18, 0, 0));

            var present = AddRegistration(scenario, 101, "Registered", "Ana", "Cruz", "2026-0001");
            AddAttendance(scenario, present, new DateTime(2026, 11, 7, 9, 5, 0), "Present");
            AddRegistration(scenario, 102, "Registered", "Ben", "Santos", "2026-0002");

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.True(dashboard.Attendance.IsFinalized);
            Assert.Equal(2, dashboard.Attendance.ExpectedCount);
            Assert.Equal(1, dashboard.Attendance.PresentCount);
            Assert.Equal(1, dashboard.Attendance.AbsentCount);
            Assert.Equal(0, dashboard.Attendance.NotCheckedInCount);
            Assert.Equal(50, dashboard.Attendance.CheckInRatePercent);
        }

        [Fact]
        public void GetEventDashboard_RecentCheckIns_AreArrivalsNewestFirstAndLimited()
        {
            var scenario = CreateScenario(
                status: "Ongoing",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 9, 30, 0));

            for (var i = 0; i < 7; i++)
            {
                var registration = AddRegistration(
                    scenario,
                    101 + i,
                    "Registered",
                    "Student" + i,
                    "Arrival",
                    "2026-10" + i.ToString("00"));
                AddAttendance(
                    scenario,
                    registration,
                    new DateTime(2026, 11, 7, 9, i, 0),
                    "Present");
            }

            var excused = AddRegistration(scenario, 120, "Registered", "Zara", "Excused", "2026-0200");
            AddAttendance(scenario, excused, new DateTime(2026, 11, 7, 9, 15, 0), "Excused");

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.Equal(6, dashboard.RecentCheckIns.Count);
            Assert.Equal("Student6 Arrival", dashboard.RecentCheckIns[0].FullName);
            Assert.Equal("9:06 AM", dashboard.RecentCheckIns[0].CheckInTime);
            Assert.DoesNotContain(dashboard.RecentCheckIns, item => item.FullName == "Zara Excused");
            Assert.Equal("BS Computer Science", dashboard.RecentCheckIns[0].Program);
        }

        [Fact]
        public void GetEventDashboard_OngoingEvent_EnablesOperationalShortcuts()
        {
            var scenario = CreateScenario(
                status: "Ongoing",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 9, 30, 0));

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.True(FindShortcut(dashboard, "Scan student pass").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Scan student pass").IsPrimary);
            Assert.True(FindShortcut(dashboard, "Register walk-in").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Display event QR").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Participant management").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Event reports").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Manage event").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Edit event details").IsEnabled);
        }

        [Fact]
        public void GetEventDashboard_CompletedEvent_DisablesCheckInShortcuts()
        {
            var scenario = CreateScenario(
                status: "Completed",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 18, 0, 0));

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            var scan = FindShortcut(dashboard, "Scan student pass");
            Assert.False(scan.IsEnabled);
            Assert.Contains("ended", scan.DisabledReason);
            Assert.False(FindShortcut(dashboard, "Register walk-in").IsEnabled);
            Assert.False(FindShortcut(dashboard, "Display event QR").IsEnabled);
            Assert.False(FindShortcut(dashboard, "Edit event details").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Participant management").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Event reports").IsEnabled);
        }

        [Fact]
        public void GetEventDashboard_StoredOngoingButEnded_UsesEffectiveCompletedStatusAndDisablesEdit()
        {
            var scenario = CreateScenario(
                status: "Ongoing",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 18, 0, 0));

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.Equal("Completed", dashboard.CurrentEvent.Status);
            Assert.False(FindShortcut(dashboard, "Scan student pass").IsEnabled);
            Assert.False(FindShortcut(dashboard, "Register walk-in").IsEnabled);
            Assert.False(FindShortcut(dashboard, "Display event QR").IsEnabled);
            Assert.False(FindShortcut(dashboard, "Edit event details").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Participant management").IsEnabled);
            Assert.True(FindShortcut(dashboard, "Event reports").IsEnabled);
        }

        [Fact]
        public void GetEventDashboard_ExplicitAbsentWhileOngoing_IsCountedAndReducesNotCheckedIn()
        {
            var scenario = CreateScenario(
                status: "Ongoing",
                start: new DateTime(2026, 11, 7, 9, 0, 0),
                end: new DateTime(2026, 11, 7, 17, 0, 0),
                clock: new DateTime(2026, 11, 7, 9, 30, 0));

            var absent = AddRegistration(scenario, 101, "Registered", "Dino", "Lim", "2026-0004");
            AddAttendance(scenario, absent, new DateTime(2026, 11, 7, 9, 7, 0), "Absent", "Manual");
            AddRegistration(scenario, 102, "Registered", "Ella", "Garcia", "2026-0005");

            var dashboard = scenario.Service.GetEventDashboard(10, "ORG-1", null);

            Assert.False(dashboard.Attendance.IsFinalized);
            Assert.Equal(1, dashboard.Attendance.AbsentCount);
            Assert.Equal(1, dashboard.Attendance.NotCheckedInCount);
            Assert.Equal(0, dashboard.Attendance.CheckInRatePercent);
        }

        [Fact]
        public void GetEventDashboard_EventFromAnotherOrganization_ReturnsNull()
        {
            var scenario = CreateScenario();
            scenario.Repository.Events.Add(new Event
            {
                Id = 20,
                OrganizationId = 2,
                Title = "Someone Else's Event",
                Venue = "Hall",
                Status = "Registration Open",
                StartTime = new DateTime(2026, 11, 8, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 8, 17, 0, 0),
                Capacity = 100
            });

            var dashboard = scenario.Service.GetEventDashboard(20, "ORG-1", null);

            Assert.Null(dashboard);
        }

        [Fact]
        public void GetEventDashboard_NoEvents_ReturnsEmptyDashboard()
        {
            var repository = new FakeEventRepository();
            repository.Organizations.Add(new Organization
            {
                Id = 1,
                OrganizationId = "ORG-1",
                Name = "Test Organization",
                Status = "Active"
            });

            var service = new EventService(repository)
            {
                Clock = () => new DateTime(2026, 11, 6, 9, 0, 0)
            };

            var dashboard = service.GetEventDashboard(null, "ORG-1", null);

            Assert.NotNull(dashboard);
            Assert.False(dashboard.HasEvents);
            Assert.Empty(dashboard.Events);
            Assert.Equal(0, dashboard.CurrentEvent.Id);
            Assert.Empty(dashboard.RecentCheckIns);
            Assert.Empty(dashboard.Shortcuts);
        }

        [Fact]
        public void GetEventDashboard_WithoutEventId_UsesNewestEvent()
        {
            var scenario = CreateScenario();
            scenario.Repository.Events.Add(new Event
            {
                Id = 20,
                OrganizationId = 1,
                Organization = scenario.Organization,
                Title = "Later Event",
                Venue = "Hall",
                Status = "Registration Open",
                StartTime = new DateTime(2026, 11, 9, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 9, 17, 0, 0),
                RegistrationDeadline = new DateTime(2026, 11, 8, 18, 0, 0),
                Capacity = 50
            });

            var dashboard = scenario.Service.GetEventDashboard(null, "ORG-1", null);

            Assert.Equal(20, dashboard.CurrentEvent.Id);
        }

        private static EventManagementShortcutViewModel FindShortcut(
            OrganizerEventDashboardViewModel dashboard,
            string label)
        {
            return dashboard.Shortcuts.Single(s => s.Label == label);
        }

        private static Scenario CreateScenario(
            string status = "Registration Open",
            DateTime? start = null,
            DateTime? end = null,
            DateTime? clock = null)
        {
            var repository = new FakeEventRepository();
            var organization = new Organization
            {
                Id = 1,
                OrganizationId = "ORG-1",
                Name = "Test Organization",
                Status = "Active"
            };
            repository.Organizations.Add(organization);

            var eventStart = start ?? new DateTime(2026, 11, 7, 9, 0, 0);
            var eventEnd = end ?? new DateTime(2026, 11, 7, 17, 0, 0);
            var ev = new Event
            {
                Id = 10,
                OrganizationId = 1,
                Organization = organization,
                Title = "Dashboard Test Event",
                Venue = "Main Hall",
                Status = status,
                StartTime = eventStart,
                EndTime = eventEnd,
                RegistrationDeadline = eventStart.AddHours(-1),
                Capacity = 8,
                AllowWaitlist = true
            };
            repository.Events.Add(ev);

            var service = new EventService(repository)
            {
                Clock = () => clock ?? new DateTime(2026, 11, 6, 9, 0, 0)
            };

            return new Scenario
            {
                Repository = repository,
                Service = service,
                Event = ev,
                Organization = organization
            };
        }

        private static EventRegistration AddRegistration(
            Scenario scenario,
            int id,
            string status,
            string firstName,
            string lastName,
            string studentNumber)
        {
            var student = new User
            {
                Id = id + 1000,
                FirstName = firstName,
                LastName = lastName,
                StudentNumber = studentNumber,
                AcademicProgram = "BS Computer Science",
                Status = "Active"
            };

            var registration = new EventRegistration
            {
                Id = id,
                EventId = scenario.Event.Id,
                Event = scenario.Event,
                StudentId = student.Id,
                Student = student,
                IndividualQrCode = "AXP-10-" + student.Id + "-ABCDEF012345",
                Status = status,
                CreatedTime = new DateTime(2026, 11, 5, 9, 0, 0),
                UpdatedTime = new DateTime(2026, 11, 5, 9, 0, 0)
            };

            scenario.Event.EventRegistrations.Add(registration);
            scenario.Repository.Users.Add(student);
            scenario.Repository.Registrations.Add(registration);
            return registration;
        }

        private static void AddAttendance(
            Scenario scenario,
            EventRegistration registration,
            DateTime checkInTime,
            string status,
            string method = "Individual_QR")
        {
            scenario.Repository.AddAttendance(new Attendance
            {
                Id = scenario.Repository.Attendances.Count + 1,
                RegistrationId = registration.Id,
                EventId = scenario.Event.Id,
                StudentId = registration.StudentId,
                Student = registration.Student,
                CheckInTime = checkInTime,
                AttendanceMethod = method,
                Status = status,
                CreatedTime = checkInTime,
                UpdatedTime = checkInTime
            });
        }

        private sealed class Scenario
        {
            public FakeEventRepository Repository { get; set; }
            public EventService Service { get; set; }
            public Event Event { get; set; }
            public Organization Organization { get; set; }
        }
    }
}
