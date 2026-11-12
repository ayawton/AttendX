using System;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class EventServiceCheckInTests
    {
        [Fact]
        public void CheckInPass_ValidPass_RecordsAttendanceAndNotifiesStudent()
        {
            var scenario = CreateScenario();

            var result = scenario.Service.CheckInPass(10, "  axp-10-2-abcdef012345  ", "ORG-1", null);

            Assert.True(result.Success);
            Assert.Equal("Present", result.Code);
            Assert.Equal("Ana Cruz", result.StudentName);
            Assert.Equal("2026-0001", result.StudentNumber);
            Assert.Equal("BS Computer Science", result.Program);
            Assert.Equal("Confirmed", result.RegistrationStatus);

            var attendance = Assert.Single(scenario.Repository.Attendances);
            Assert.Equal(100, attendance.RegistrationId);
            Assert.Equal(10, attendance.EventId);
            Assert.Equal(2, attendance.StudentId);
            Assert.Equal("Individual_QR", attendance.AttendanceMethod);
            Assert.Equal("Present", attendance.Status);
            Assert.Equal(new DateTime(2026, 11, 6, 9, 5, 0), attendance.CheckInTime);

            var notification = Assert.Single(scenario.Repository.Notifications);
            Assert.Equal(2, notification.UserId);
            Assert.Equal(10, notification.EventId);
            Assert.Equal("Attendance", notification.Type);
        }

        [Fact]
        public void CheckInPass_LateArrival_RecordsLateStatus()
        {
            var scenario = CreateScenario();
            scenario.Service.Clock = () => new DateTime(2026, 11, 6, 9, 30, 0);

            var result = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.True(result.Success);
            Assert.Equal("Late", result.Code);
            Assert.Equal("Late", Assert.Single(scenario.Repository.Attendances).Status);
        }

        [Fact]
        public void CheckInPass_SecondScan_IsRejectedWithoutAddingARow()
        {
            var scenario = CreateScenario();

            var first = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);
            var second = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.True(first.Success);
            Assert.False(second.Success);
            Assert.Equal("AlreadyCheckedIn", second.Code);
            Assert.Single(scenario.Repository.Attendances);
            Assert.Single(scenario.Repository.Notifications);
        }

        [Fact]
        public void CheckInPass_UnknownPass_IsRejected()
        {
            var scenario = CreateScenario();

            var result = scenario.Service.CheckInPass(10, "AXP-10-2-000000000000", "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("InvalidPass", result.Code);
            Assert.Empty(scenario.Repository.Attendances);
        }

        [Fact]
        public void CheckInPass_PassForAnotherEvent_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Repository.Events.Add(new Event
            {
                Id = 20,
                OrganizationId = 1,
                Title = "Another Event",
                Venue = "Hall",
                Status = "Ongoing",
                StartTime = new DateTime(2026, 11, 6, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 6, 17, 0, 0),
                Capacity = 100
            });

            var result = scenario.Service.CheckInPass(20, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("WrongEvent", result.Code);
            Assert.Empty(scenario.Repository.Attendances);
        }

        [Theory]
        [InlineData("Cancelled")]
        [InlineData("Waitlisted")]
        public void CheckInPass_UnconfirmedRegistration_IsRejected(string registrationStatus)
        {
            var scenario = CreateScenario();
            scenario.Registration.Status = registrationStatus;

            var result = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("NotConfirmed", result.Code);
            Assert.Empty(scenario.Repository.Attendances);
        }

        [Fact]
        public void CheckInPass_BeforeTheEventStarts_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Event.Status = "Registration Open";
            scenario.Service.Clock = () => new DateTime(2026, 11, 6, 8, 30, 0);

            var result = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("NotStarted", result.Code);
        }

        [Fact]
        public void CheckInPass_AfterTheEventEnds_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Service.Clock = () => new DateTime(2026, 11, 6, 18, 0, 0);

            var result = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("Ended", result.Code);
        }

        [Fact]
        public void CheckInPass_CancelledEvent_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Event.Status = "Cancelled";

            var result = scenario.Service.CheckInPass(10, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("Ended", result.Code);
        }

        [Fact]
        public void CheckInPass_EventFromAnotherOrganization_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Repository.Events.Add(new Event
            {
                Id = 20,
                OrganizationId = 2,
                Title = "Someone Else's Event",
                Venue = "Hall",
                Status = "Ongoing",
                StartTime = new DateTime(2026, 11, 6, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 6, 17, 0, 0),
                Capacity = 100
            });

            var result = scenario.Service.CheckInPass(20, scenario.Registration.IndividualQrCode, "ORG-1", null);

            Assert.False(result.Success);
            Assert.Equal("EventNotFound", result.Code);
        }

        [Fact]
        public void GetScanPassPage_OngoingEvent_EnablesScanning()
        {
            var scenario = CreateScenario();

            var page = scenario.Service.GetScanPassPage(10, "ORG-1", null);

            Assert.NotNull(page);
            Assert.Equal(10, page.CurrentEvent.Id);
            Assert.True(page.CanScan);
            Assert.Null(page.ScanDisabledReason);
        }

        [Fact]
        public void GetScanPassPage_EndedEvent_DisablesScanning()
        {
            var scenario = CreateScenario();
            scenario.Service.Clock = () => new DateTime(2026, 11, 6, 18, 0, 0);

            var page = scenario.Service.GetScanPassPage(10, "ORG-1", null);

            Assert.NotNull(page);
            Assert.False(page.CanScan);
            Assert.Contains("ended", page.ScanDisabledReason);
        }

        [Fact]
        public void RegenerateEventQr_ReplacesTheCurrentCode()
        {
            var scenario = CreateScenario();
            scenario.Event.EventQrCode = "EVT-1-AAAAAAAAAAAA";

            var newCode = scenario.Service.RegenerateEventQr(10, "ORG-1", null);

            Assert.NotEqual("EVT-1-AAAAAAAAAAAA", newCode);
            Assert.StartsWith("EVT-1-", newCode);
            Assert.Equal(newCode, scenario.Event.EventQrCode);
        }

        [Fact]
        public void RegenerateEventQr_ForCompletedEvent_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Event.Status = "Completed";

            Assert.Throws<System.IO.InvalidDataException>(() => scenario.Service.RegenerateEventQr(10, "ORG-1", null));
        }

        [Fact]
        public void RegenerateEventQr_ForAnotherOrganization_IsRejected()
        {
            var scenario = CreateScenario();
            scenario.Repository.Events.Add(new Event
            {
                Id = 20,
                OrganizationId = 2,
                Title = "Someone Else's Event",
                Venue = "Hall",
                Status = "Ongoing",
                StartTime = new DateTime(2026, 11, 6, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 6, 17, 0, 0),
                Capacity = 100
            });

            Assert.Throws<UnauthorizedAccessException>(() => scenario.Service.RegenerateEventQr(20, "ORG-1", null));
        }

        private static Scenario CreateScenario()
        {
            var repository = new FakeEventRepository();

            var organization = new Organization
            {
                Id = 1,
                OrganizationId = "ORG-1",
                Name = "Test Organization",
                Status = "Active"
            };

            var student = new User
            {
                Id = 2,
                FirstName = "Ana",
                LastName = "Cruz",
                StudentNumber = "2026-0001",
                AcademicProgram = "BS Computer Science",
                Status = "Active"
            };

            var ev = new Event
            {
                Id = 10,
                OrganizationId = 1,
                Organization = organization,
                Title = "QR Test Event",
                Venue = "Main Hall",
                Status = "Ongoing",
                StartTime = new DateTime(2026, 11, 6, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 6, 17, 0, 0),
                RegistrationDeadline = new DateTime(2026, 11, 5, 18, 0, 0),
                Capacity = 100
            };

            var registration = new EventRegistration
            {
                Id = 100,
                EventId = 10,
                Event = ev,
                StudentId = 2,
                Student = student,
                IndividualQrCode = "AXP-10-2-ABCDEF012345",
                Status = "Registered"
            };
            ev.EventRegistrations.Add(registration);

            repository.Organizations.Add(organization);
            repository.Users.Add(student);
            repository.Events.Add(ev);
            repository.Registrations.Add(registration);

            var service = new EventService(repository)
            {
                Clock = () => new DateTime(2026, 11, 6, 9, 5, 0)
            };

            return new Scenario
            {
                Repository = repository,
                Service = service,
                Event = ev,
                Registration = registration
            };
        }

        private sealed class Scenario
        {
            public FakeEventRepository Repository { get; set; }
            public EventService Service { get; set; }
            public Event Event { get; set; }
            public EventRegistration Registration { get; set; }
        }
    }
}
