using System;
using System.IO;
using System.Linq;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class AttendanceModificationTests
    {
        [Fact]
        public void StatusChange_AppendsModificationLogAndActivityLog()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            harness.Service.RecordManualAttendance(
                100, "Absent", "Medical appointment", "Student provided a medical certificate.",
                AuditHarness.StaffLogin, null);

            var attendance = Assert.Single(harness.Repository.Attendances);
            Assert.Equal("Absent", attendance.Status);
            Assert.Equal(5, attendance.UpdatedBy);

            var log = Assert.Single(harness.Repository.AttendanceModificationLogs);
            Assert.Equal(500, log.AttendanceId);
            Assert.Equal("Present", log.PreviousStatus);
            Assert.Equal("Absent", log.NewStatus);
            Assert.Equal("Student provided a medical certificate.", log.Reason);
            Assert.Equal(5, log.CreatedBy);
            Assert.Equal("Sara Staff", $"{log.CreatedByNavigation.FirstName} {log.CreatedByNavigation.LastName}");

            var activity = Assert.Single(harness.ActivityLogs.Logs);
            Assert.Equal("Attendance", activity.Module);
            Assert.Equal("Status changed", activity.Action);
            Assert.Contains("Present to Absent", activity.Details);
            Assert.Contains("medical certificate", activity.Details);
            Assert.Equal(5, activity.CreatedBy);
        }

        [Fact]
        public void StatusChange_WithoutReason_IsRejectedAndNothingChanges()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            var error = Assert.Throws<InvalidDataException>(() =>
                harness.Service.RecordManualAttendance(
                    100, "Absent", null, "   ", AuditHarness.StaffLogin, null));

            Assert.Contains("reason is required", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Present", harness.Repository.Attendances.Single().Status);
            Assert.Empty(harness.Repository.AttendanceModificationLogs);
            Assert.Empty(harness.ActivityLogs.Logs);
        }

        [Fact]
        public void SameStatusAndNotes_DoesNotWriteAHistoryRow()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            harness.Service.RecordManualAttendance(
                100, "Present", null, "No change", AuditHarness.StaffLogin, null);

            Assert.Empty(harness.Repository.AttendanceModificationLogs);
            Assert.Empty(harness.ActivityLogs.Logs);
        }

        [Fact]
        public void FirstManualRecord_CreatesAttendanceAndHistory()
        {
            var harness = AuditHarness.Create();

            harness.Service.RecordManualAttendance(
                100, "Late", "Arrived at 10:15", null, AuditHarness.StaffLogin, null);

            var attendance = Assert.Single(harness.Repository.Attendances);
            Assert.Equal("Manual", attendance.AttendanceMethod);
            Assert.Equal("Late", attendance.Status);

            var log = Assert.Single(harness.Repository.AttendanceModificationLogs);
            Assert.Equal("None", log.PreviousStatus);
            Assert.Equal("Late", log.NewStatus);
            Assert.Equal("Manual attendance recorded", log.Reason);

            var activity = Assert.Single(harness.ActivityLogs.Logs);
            Assert.Equal("Manual recorded", activity.Action);
        }

        [Fact]
        public void OrganizerWithOrganizationAccount_WritesHistoryWithoutAUserRow()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            harness.Service.RecordManualAttendance(
                100, "Excused", null, "Approved excuse", AuditHarness.OrgLogin, null);

            var log = Assert.Single(harness.Repository.AttendanceModificationLogs);
            Assert.Null(log.CreatedBy);
            Assert.Equal("Excused", log.NewStatus);

            var activity = Assert.Single(harness.ActivityLogs.Logs);
            Assert.Null(activity.CreatedBy);
            Assert.Contains("actor: ORG-1", activity.Details);
        }

        [Fact]
        public void ParticipantHistory_IncludesModificationLogs()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");
            harness.Service.RecordManualAttendance(
                100, "Late", null, "Traffic delay", AuditHarness.StaffLogin, null);

            var participants = harness.Service.GetEventParticipants(
                10, AuditHarness.StaffLogin, null);

            var participant = Assert.Single(participants);
            var history = Assert.Single(participant.StudentAttendanceHistory);
            var log = Assert.Single(history.ModificationLogs);
            Assert.Equal("Present", log.PreviousStatus);
            Assert.Equal("Late", log.NewStatus);
            Assert.Equal("Traffic delay", log.Reason);
            Assert.Equal("Sara Staff", log.ActorName);
        }
    }
}
