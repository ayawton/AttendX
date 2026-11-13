using System;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.Services;
using Xunit;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.Tests
{
    public class OrganizationLoginTests : IDisposable
    {
        private const string Password = "TestPassword12";
        private const string Email = "officers@example.test";
        private const string OrganizationId = "ORG-BSCS-1001";
        private readonly string _previousKey = PasswordManager.secretKey;

        public OrganizationLoginTests() => PasswordManager.secretKey = "AttendX test key";

        public void Dispose() => PasswordManager.secretKey = _previousKey;

        [Theory]
        [InlineData(" OFFICERS@example.test ")]
        [InlineData(OrganizationId)]
        public void ActiveOrganizerCanSignInAndKeepsTheGeneratedId(string login)
        {
            var service = CreateService("Active", out _);
            User user = null;

            Assert.Equal(LoginResult.Success, service.AuthenticateUser(login, Password, ref user));
            Assert.Equal("Organizer", user.UserId);
            Assert.Equal(OrganizationId, user.StudentNumber);
        }

        [Theory]
        [InlineData("Pending")]
        [InlineData("Rejected")]
        [InlineData("Inactive")]
        public void BlockedOrganizerCannotSignInOrSeeItsId(string status)
        {
            var service = CreateService(status, out _);
            User user = null;

            Assert.Equal(LoginResult.Failed, service.AuthenticateUser(Email, Password, ref user));
            Assert.Null(user);
            var reason = service.GetLoginBlockReason(Email, Password);
            Assert.False(string.IsNullOrWhiteSpace(reason));
            Assert.DoesNotContain(OrganizationId, reason);
        }

        [Fact]
        public void SharedOrganizationCredentialsCannotSelectAnArbitraryAccount()
        {
            var service = CreateService("Active", out var repository);
            repository.Organizations.Add(CreateOrganization("ORG-BSIT-1002", "Active"));
            User user = null;

            Assert.Equal(LoginResult.Failed, service.AuthenticateUser(Email, Password, ref user));
            Assert.Null(user);
            Assert.Equal(LoginResult.Success, service.AuthenticateUser(OrganizationId, Password, ref user));
        }

        [Fact]
        public void IndividualsStillSignInByStudentId()
        {
            var service = CreateService("Active", out var repository);
            repository.Users.Add(new User
            {
                StudentNumber = "12345678",
                Email = "student@example.test",
                PasswordHash = PasswordManager.EncryptPassword(Password),
                Status = "Active"
            });
            User user = null;

            Assert.Equal(LoginResult.Failed, service.AuthenticateUser("student@example.test", Password, ref user));
            Assert.Equal(LoginResult.Success, service.AuthenticateUser("12345678", Password, ref user));
        }

        private static UserService CreateService(string status, out FakeUserRepository repository)
        {
            repository = new FakeUserRepository();
            repository.Organizations.Add(CreateOrganization(OrganizationId, status));
            return new UserService(repository, null);
        }

        private static Organization CreateOrganization(string id, string status) => new Organization
        {
            OrganizationId = id,
            ContactEmail = Email,
            Name = "Computing Society",
            PasswordHash = PasswordManager.EncryptPassword(Password),
            Status = status
        };
    }
}
