using System;
using System.IO;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.ServiceModels;
using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class DataValidationTests
    {
        [Fact]
        public void CreateEvent_RejectsUnknownSubmitAction()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.SubmitAction = "Approve";

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CreateEvent_RejectsTitleThatIsTooLong()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.Title = new string('x', 201);

            var error = Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));

            Assert.Contains("200", error.Message);
        }

        [Fact]
        public void CreateEvent_RejectsDescriptionThatIsTooLong()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.Description = new string('x', 10001);

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CreateEvent_RejectsEndBeforeStart()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.EndTime = model.StartTime.AddHours(-1);

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CreateEvent_RejectsDeadlineAfterStart()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.RegistrationDeadline = model.StartTime.AddHours(1);

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(100001)]
        public void CreateEvent_RejectsCapacityOutOfRange(int capacity)
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.Capacity = capacity;

            var error = Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));

            Assert.Contains("capacity", error.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void CreateEvent_RejectsNullDescriptionWithoutThrowingNullReference()
        {
            var harness = AuditHarness.Create();
            var model = ValidEventModel();
            model.Description = null;

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CreateEvent(model, null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void ManualAttendance_RejectsUnknownStatus()
        {
            var harness = AuditHarness.Create();

            var error = Assert.Throws<InvalidDataException>(() =>
                harness.Service.RecordManualAttendance(
                    100, "Maybe", null, null, AuditHarness.StaffLogin, null));

            Assert.Contains("valid attendance status", error.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void ManualAttendance_RejectsNotesThatAreTooLong()
        {
            var harness = AuditHarness.Create();

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.RecordManualAttendance(
                    100, "Present", new string('n', 2001), null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void ManualAttendance_RejectsReasonThatIsTooLong()
        {
            var harness = AuditHarness.Create();
            harness.AddAttendance("Present");

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.RecordManualAttendance(
                    100, "Absent", null, new string('r', 1001), AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void EventStatus_RejectsInvalidTransition()
        {
            var harness = AuditHarness.Create();

            var error = Assert.Throws<InvalidDataException>(() =>
                harness.Service.UpdateEventStatus(
                    10, "Completed", AuditHarness.StaffLogin, null));

            Assert.Contains("cannot be changed", error.Message);
            Assert.Equal("Registration Open", harness.Event.Status);
        }

        [Fact]
        public void EventStatus_AllowsOngoingThenCompleted()
        {
            var harness = AuditHarness.Create();

            harness.Service.UpdateEventStatus(10, "Ongoing", AuditHarness.StaffLogin, null);
            Assert.Equal("Ongoing", harness.Event.Status);

            harness.Service.UpdateEventStatus(10, "Completed", AuditHarness.StaffLogin, null);
            Assert.Equal("Completed", harness.Event.Status);
        }

        [Fact]
        public void CancelEvent_RequiresReason()
        {
            var harness = AuditHarness.Create();

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CancelEvent(10, "  ", AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void CancelParticipantRegistration_RequiresReason()
        {
            var harness = AuditHarness.Create();

            Assert.Throws<InvalidDataException>(() =>
                harness.Service.CancelParticipantRegistrationByOrganizer(
                    100, null, AuditHarness.StaffLogin, null));
        }

        [Fact]
        public void StudentRegistration_RejectsWeakPassword()
        {
            var users = new FakeUserRepository();
            users.Organizations.Add(new Organization { Id = 1, Status = "Active", Course = "BS Computer Science" });
            var service = new UserService(users, null, new AuditService(new FakeActivityLogRepository(), users));
            var model = ValidStudentModel();
            model.Password = "short";
            model.ConfirmPassword = "short";

            var error = Assert.Throws<InvalidDataException>(() => service.AddUser(model));

            Assert.Contains("at least 8 characters", error.Message);
        }

        [Fact]
        public void StudentRegistration_RejectsInvalidEmail()
        {
            var users = new FakeUserRepository();
            users.Organizations.Add(new Organization { Id = 1, Status = "Active", Course = "BS Computer Science" });
            var service = new UserService(users, null, new AuditService(new FakeActivityLogRepository(), users));
            var model = ValidStudentModel();
            model.Email = "not-an-email";

            Assert.Throws<InvalidDataException>(() => service.AddUser(model));
        }

        [Fact]
        public void StudentRegistration_RejectsStudentNumberThatIsTooLong()
        {
            var users = new FakeUserRepository();
            users.Organizations.Add(new Organization { Id = 1, Status = "Active", Course = "BS Computer Science" });
            var service = new UserService(users, null, new AuditService(new FakeActivityLogRepository(), users));
            var model = ValidStudentModel();
            model.StudentIdNumber = new string('1', 51);

            Assert.Throws<InvalidDataException>(() => service.AddUser(model));
        }

        private static UserViewModel ValidStudentModel()
        {
            return new UserViewModel
            {
                FirstName = "Test",
                LastName = "Student",
                Email = "test.student@attendx.test",
                StudentIdNumber = "2026-0010",
                Program = "BS Computer Science",
                Password = "Password1",
                ConfirmPassword = "Password1"
            };
        }

        private static OrganizerCreateEventViewModel ValidEventModel()
        {
            var start = new DateTime(2026, 12, 10, 9, 0, 0);
            return new OrganizerCreateEventViewModel
            {
                Title = "Valid Event",
                Description = "A valid event description.",
                Category = "Academic",
                Venue = "Auditorium " + Guid.NewGuid().ToString("N"),
                StartTime = start,
                EndTime = start.AddHours(8),
                RegistrationDeadline = start.AddDays(-1),
                Capacity = 100,
                SubmitAction = "Publish"
            };
        }
    }
}
