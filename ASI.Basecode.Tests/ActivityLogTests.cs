using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class ActivityLogTests
    {
        [Fact]
        public void Record_WritesAnAppendOnlyAuditRow()
        {
            var logs = new FakeActivityLogRepository();
            var users = new FakeUserRepository();
            users.Users.Add(new User { Id = 7, StudentNumber = "2026-0007", FirstName = "A", LastName = "B", Email = "a@b.test" });
            var audit = new AuditService(logs, users);

            audit.Record("Users", "Created", 42, "A user was created.", 7);

            var log = Assert.Single(logs.Logs);
            Assert.Equal("Users", log.Module);
            Assert.Equal("Created", log.Action);
            Assert.Equal(42, log.RecordId);
            Assert.Equal("A user was created.", log.Details);
            Assert.Equal(7, log.CreatedBy);
        }

        [Fact]
        public void RecordForLogin_ResolvesTheActorByStudentNumberOrEmail()
        {
            var logs = new FakeActivityLogRepository();
            var users = new FakeUserRepository();
            users.Users.Add(new User { Id = 9, StudentNumber = "2026-0009", Email = "nine@attendx.test" });
            var audit = new AuditService(logs, users);

            audit.RecordForLogin("Events", "Created", 10, "Event created.", "2026-0009");
            audit.RecordForLogin("Events", "Updated", 10, "Event updated.", "nine@attendx.test");

            Assert.Equal(2, logs.Logs.Count);
            Assert.All(logs.Logs, log => Assert.Equal(9, log.CreatedBy));
        }

        [Fact]
        public void Record_WithNoUserRow_KeepsTheOrganizationAccountLabel()
        {
            var logs = new FakeActivityLogRepository();
            var audit = new AuditService(logs, new FakeUserRepository());

            audit.Record("Attendance", "Status changed", 1, "Status changed.", null, "ORG-BSCS-1004");

            var log = Assert.Single(logs.Logs);
            Assert.Null(log.CreatedBy);
            Assert.Contains("actor: ORG-BSCS-1004", log.Details);
        }

        [Fact]
        public void Record_DoesNotThrowWhenTheAuditStoreFails()
        {
            var logs = new FakeActivityLogRepository { ThrowOnAdd = true };
            var audit = new AuditService(logs, new FakeUserRepository());

            var exception = Record.Exception(() => audit.Record("Users", "Created", 1, "details", 1));

            Assert.Null(exception);
        }

        [Fact]
        public void AdminLogsPage_FiltersByModuleAndPaginates()
        {
            var activityLogs = new FakeActivityLogRepository();
            for (var i = 1; i <= 60; i++)
            {
                activityLogs.AddActivityLog(new ActivityLog
                {
                    Module = i % 2 == 0 ? "Events" : "Users",
                    Action = "Updated",
                    RecordId = i,
                    Details = "Entry " + i,
                    CreatedTime = new DateTime(2026, 11, 1).AddMinutes(i)
                });
            }

            var admin = new AdminService(new EmptyAdminRepository(), activityLogs, new AuditService(activityLogs, new FakeUserRepository()));

            var page = admin.GetLogsPage(null, "Events", null, null, 1);

            Assert.Equal(30, page.Total);
            Assert.Single(page.Items.Select(i => i.Module).Distinct());
            Assert.Equal("Events", page.Items.First().Module);
            Assert.Equal(1, page.Page);
            Assert.Equal(1, page.TotalPages);
        }

        private sealed class EmptyAdminRepository : IAdminRepository
        {
            public IQueryable<User> GetUsers() => Array.Empty<User>().AsQueryable();
            public IQueryable<Organization> GetOrganizations() => Array.Empty<Organization>().AsQueryable();
            public IQueryable<OrganizationMember> GetOrganizationMembers() => Array.Empty<OrganizationMember>().AsQueryable();
            public IQueryable<Event> GetEvents() => Array.Empty<Event>().AsQueryable();
            public IQueryable<EventRegistration> GetEventRegistrations() => Array.Empty<EventRegistration>().AsQueryable();
            public IQueryable<Attendance> GetAttendances() => Array.Empty<Attendance>().AsQueryable();
            public void AddUser(User user) { }
            public void UpdateUser(User user) { }
            public void DeleteUser(User user) { }
            public void UpdateOrganization(Organization organization) { }
            public void AddOrganizationMember(OrganizationMember member) { }
            public void UpdateOrganizationMember(OrganizationMember member) { }
        }
    }
}
