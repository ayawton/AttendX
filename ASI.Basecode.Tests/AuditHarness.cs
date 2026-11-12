using System;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Services;

namespace ASI.Basecode.Tests
{
    /// <summary>
    /// Shared in-memory fixture for the audit, security, validation and preservation tests.
    /// Organization 1 (ORG-1) has an active staff user (2026-0005) and a regular member (2026-0006).
    /// Event 10 belongs to organization 1; registration 100 is a confirmed registration for student 2.
    /// </summary>
    public class AuditHarness
    {
        public FakeEventRepository Repository { get; } = new FakeEventRepository();
        public FakeActivityLogRepository ActivityLogs { get; } = new FakeActivityLogRepository();
        public FakeUserRepository Users { get; } = new FakeUserRepository();
        public EventService Service { get; private set; }

        public Organization Organization { get; private set; }
        public User StaffUser { get; private set; }
        public User MemberUser { get; private set; }
        public User Student { get; private set; }
        public Event Event { get; private set; }
        public EventRegistration Registration { get; private set; }

        public const string StaffLogin = "2026-0005";
        public const string MemberLogin = "2026-0006";
        public const string OrgLogin = "ORG-1";

        public static AuditHarness Create()
        {
            var harness = new AuditHarness();
            harness.Build();
            return harness;
        }

        private void Build()
        {
            Organization = new Organization
            {
                Id = 1,
                OrganizationId = OrgLogin,
                Name = "Test Organization",
                Course = "BS Computer Science",
                Status = "Active"
            };
            Repository.Organizations.Add(Organization);
            Users.Organizations.Add(Organization);

            StaffUser = new User
            {
                Id = 5,
                UserId = "Staff",
                StudentNumber = StaffLogin,
                FirstName = "Sara",
                LastName = "Staff",
                Email = "sara.staff@attendx.test",
                Status = "Active"
            };
            MemberUser = new User
            {
                Id = 6,
                UserId = "Student",
                StudentNumber = MemberLogin,
                FirstName = "Mia",
                LastName = "Member",
                Email = "mia.member@attendx.test",
                Status = "Active"
            };
            Student = new User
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

            Repository.Users.Add(StaffUser);
            Repository.Users.Add(MemberUser);
            Repository.Users.Add(Student);
            Users.Users.Add(StaffUser);
            Users.Users.Add(MemberUser);
            Users.Users.Add(Student);

            var adminMembership = new OrganizationMember
            {
                Id = 1,
                OrganizationId = 1,
                UserId = StaffUser.Id,
                MemberRole = "Admin",
                Status = "Active"
            };
            var memberMembership = new OrganizationMember
            {
                Id = 2,
                OrganizationId = 1,
                UserId = MemberUser.Id,
                MemberRole = "Member",
                Status = "Active"
            };
            Repository.OrganizationMembers.Add(adminMembership);
            Repository.OrganizationMembers.Add(memberMembership);
            Users.OrganizationMembers.Add(adminMembership);
            Users.OrganizationMembers.Add(memberMembership);

            Event = new Event
            {
                Id = 10,
                OrganizationId = 1,
                Organization = Organization,
                Title = "Audit Test Event",
                Description = "Event used by the audit tests.",
                Category = "Academic",
                Venue = "Main Hall",
                Status = "Registration Open",
                StartTime = new DateTime(2026, 11, 7, 9, 0, 0),
                EndTime = new DateTime(2026, 11, 7, 17, 0, 0),
                RegistrationDeadline = new DateTime(2026, 11, 6, 18, 0, 0),
                Capacity = 50
            };

            Registration = new EventRegistration
            {
                Id = 100,
                EventId = Event.Id,
                Event = Event,
                StudentId = Student.Id,
                Student = Student,
                IndividualQrCode = "AXP-10-2-ABCDEF012345",
                Status = "Registered",
                CreatedTime = new DateTime(2026, 11, 1, 9, 0, 0),
                UpdatedTime = new DateTime(2026, 11, 1, 9, 0, 0)
            };

            Event.EventRegistrations.Add(Registration);
            Repository.Events.Add(Event);
            Repository.Registrations.Add(Registration);

            Service = new EventService(Repository, new AuditService(ActivityLogs, Users))
            {
                Clock = () => new DateTime(2026, 11, 7, 10, 0, 0)
            };
        }

        public Attendance AddAttendance(string status = "Present", string method = "Individual_QR")
        {
            var attendance = new Attendance
            {
                Id = 500,
                RegistrationId = Registration.Id,
                EventId = Event.Id,
                StudentId = Student.Id,
                CheckInTime = new DateTime(2026, 11, 7, 9, 5, 0),
                AttendanceMethod = method,
                Status = status,
                CreatedTime = new DateTime(2026, 11, 7, 9, 5, 0),
                UpdatedTime = new DateTime(2026, 11, 7, 9, 5, 0)
            };

            Repository.AddAttendance(attendance);
            return attendance;
        }
    }
}
