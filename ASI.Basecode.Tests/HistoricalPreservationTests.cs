using System;
using System.Linq;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class HistoricalPreservationTests
    {
        [Fact]
        public void ManualCorrection_KeepsAttendanceIdentityAndCheckInMethod()
        {
            var harness = AuditHarness.Create();
            var attendance = harness.AddAttendance("Present");
            var originalId = attendance.Id;
            var originalCheckIn = attendance.CheckInTime;
            var originalMethod = attendance.AttendanceMethod;

            harness.Service.RecordManualAttendance(
                100, "Absent", null, "Corrected after review", AuditHarness.StaffLogin, null);

            var current = Assert.Single(harness.Repository.Attendances);
            Assert.Equal(originalId, current.Id);
            Assert.Equal(originalCheckIn, current.CheckInTime);
            Assert.Equal(originalMethod, current.AttendanceMethod);
            Assert.Single(harness.Repository.AttendanceModificationLogs);
        }

        [Fact]
        public void CancellingAnEvent_KeepsRegistrationsAndAttendance()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            harness.Service.CancelEvent(10, "Typhoon warning", AuditHarness.StaffLogin, null);

            Assert.Equal("Cancelled", harness.Event.Status);
            Assert.Single(harness.Repository.Registrations);
            Assert.Single(harness.Repository.Attendances);
            Assert.Equal("Registered", harness.Repository.Registrations.Single().Status);
        }

        [Fact]
        public void CancelledRegistration_RemainsVisibleInAttendanceHistory()
        {
            var harness = AuditHarness.Create();
            harness.Repository.Registrations.Single().Status = "Cancelled";
            harness.Repository.Registrations.Single().CancellationReason = "Cancelled by student";

            var history = harness.Service.GetOrganizationAttendanceHistory(
                10, AuditHarness.StaffLogin, null);

            var entry = Assert.Single(history);
            Assert.Equal("Cancelled", entry.RegistrationStatus);
            Assert.Contains("Cancelled by student", entry.Notes);
        }

        [Fact]
        public void CompletedEvent_IsReadOnly()
        {
            var harness = AuditHarness.Create();
            harness.Event.Status = "Completed";

            Assert.Throws<System.IO.InvalidDataException>(() =>
                harness.Service.UpdateEventStatus(10, "Ongoing", AuditHarness.StaffLogin, null));
            Assert.Throws<System.IO.InvalidDataException>(() =>
                harness.Service.CancelEvent(10, "Too late", AuditHarness.StaffLogin, null));
        }
    }
}
