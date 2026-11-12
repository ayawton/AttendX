using System;
using System.IO;
using System.Linq;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class PermissionValidationTests
    {
        [Fact]
        public void UnknownLogin_GetsNoOrganizerEvents()
        {
            var harness = AuditHarness.Create();

            var events = harness.Service.GetOrganizerEvents("UNKNOWN", null);

            Assert.Empty(events);
        }

        [Fact]
        public void RegularMember_CannotUseTheOrganizerWorkspace()
        {
            var harness = AuditHarness.Create();

            var events = harness.Service.GetOrganizerEvents(AuditHarness.MemberLogin, null);

            Assert.Empty(events);
        }

        [Fact]
        public void ActiveStaffMember_SeesOnlyTheirOrganizationsEvents()
        {
            var harness = AuditHarness.Create();
            AddForeignEvent(harness);

            var events = harness.Service.GetOrganizerEvents(AuditHarness.StaffLogin, null);

            var only = Assert.Single(events);
            Assert.Equal(10, only.Id);
        }

        [Fact]
        public void CrossOrganizationEvent_IsNotReturned()
        {
            var harness = AuditHarness.Create();
            AddForeignEvent(harness);

            var ev = harness.Service.GetOrganizerEvent(20, AuditHarness.StaffLogin, null);

            Assert.Null(ev);
        }

        [Fact]
        public void CrossOrganizationEdit_IsRejected()
        {
            var harness = AuditHarness.Create();
            AddForeignEvent(harness);

            Assert.Throws<UnauthorizedAccessException>(() =>
                harness.Service.GetEventForEdit(20, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CrossOrganizationParticipants_AreRejected()
        {
            var harness = AuditHarness.Create();
            AddForeignEvent(harness);

            Assert.Throws<UnauthorizedAccessException>(() =>
                harness.Service.GetEventParticipants(20, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CrossOrganizationAttendanceChange_IsRejected()
        {
            var harness = AuditHarness.Create();
            var foreign = AddForeignEvent(harness);
            var registration = new EventRegistration
            {
                Id = 200,
                EventId = foreign.Id,
                Event = foreign,
                StudentId = harness.Student.Id,
                Student = harness.Student,
                Status = "Registered"
            };
            foreign.EventRegistrations.Add(registration);
            harness.Repository.Registrations.Add(registration);

            Assert.Throws<UnauthorizedAccessException>(() =>
                harness.Service.RecordManualAttendance(
                    200, "Absent", null, "Not allowed", AuditHarness.StaffLogin, null));

            Assert.Empty(harness.Repository.AttendanceModificationLogs);
        }

        [Fact]
        public void CrossOrganizationEventCancellation_IsRejected()
        {
            var harness = AuditHarness.Create();
            AddForeignEvent(harness);

            Assert.Throws<UnauthorizedAccessException>(() =>
                harness.Service.CancelEvent(20, "Testing", AuditHarness.StaffLogin, null));

            Assert.Equal("Registration Open", harness.Repository.Events.Single(e => e.Id == 20).Status);
        }

        [Fact]
        public void ParticipantHistory_DoesNotLeakOtherOrganizations()
        {
            var harness = AuditHarness.Create();
            var foreign = AddForeignEvent(harness);
            var foreignRegistration = new EventRegistration
            {
                Id = 300,
                EventId = foreign.Id,
                Event = foreign,
                StudentId = harness.Student.Id,
                Student = harness.Student,
                Status = "Registered"
            };
            foreign.EventRegistrations.Add(foreignRegistration);
            harness.Repository.Registrations.Add(foreignRegistration);

            var participants = harness.Service.GetEventParticipants(
                10, AuditHarness.StaffLogin, null);

            var participant = Assert.Single(participants);
            var history = Assert.Single(participant.StudentAttendanceHistory);
            Assert.Equal(10, history.EventId);
            Assert.DoesNotContain(participant.StudentAttendanceHistory, h => h.EventId == 20);
        }

        [Fact]
        public void OrganizationStaffService_DoesNotFallBackToAnotherOrganization()
        {
            var harness = AuditHarness.Create();
            var service = new OrganizationStaffService(harness.Users);

            Assert.False(service.CanManageStaff("NOBODY"));
            Assert.True(service.CanManageStaff(AuditHarness.OrgLogin));
            Assert.True(service.CanManageStaff(AuditHarness.StaffLogin));
            Assert.False(service.CanManageStaff(AuditHarness.MemberLogin));

            var memberPage = service.GetStaffList(AuditHarness.MemberLogin, null, null, null, 1);
            Assert.False(memberPage.HasOrganization);
            Assert.Empty(memberPage.Staff);
        }

        private static Event AddForeignEvent(AuditHarness harness)
        {
            var foreignOrg = new Organization
            {
                Id = 2,
                OrganizationId = "ORG-2",
                Name = "Other Organization",
                Status = "Active"
            };
            var foreign = new Event
            {
                Id = 20,
                OrganizationId = 2,
                Organization = foreignOrg,
                Title = "Someone Else's Event",
                Venue = "Other Hall",
                Status = "Registration Open",
                StartTime = new DateTime(2026, 11, 8, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 8, 17, 0, 0),
                RegistrationDeadline = new DateTime(2026, 11, 7, 18, 0, 0),
                Capacity = 100
            };

            harness.Repository.Organizations.Add(foreignOrg);
            harness.Repository.Events.Add(foreign);
            harness.Users.Organizations.Add(foreignOrg);
            return foreign;
        }
    }
}
