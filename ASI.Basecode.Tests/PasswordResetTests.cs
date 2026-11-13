using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class PasswordResetTests : IDisposable
    {
        private const string UserLogin = "2026-1000";
        private const string UserEmail = "test.student@attendx.test";
        private const string OrgLogin = "ORG-TEST-1001";
        private const string OrgEmail = "org@attendx.test";
        private const string OldPassword = "OldPassword1";

        private readonly string _previousKey = PasswordManager.secretKey;

        public PasswordResetTests()
        {
            PasswordManager.secretKey = "AttendX recovery test key";
        }

        public void Dispose()
        {
            PasswordManager.secretKey = _previousKey;
        }

        [Fact]
        public void LegacySeeder_FillsThreeTemporaryAnswers_ForStudentsAndOrganizations()
        {
            var h = Harness.Create(this);
            var seeder = new LegacyRecoveryAnswerSeeder(h.Users, h.Security, null,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<LegacyRecoveryAnswerSeeder>.Instance);

            var seeded = seeder.Seed();

            Assert.Equal(2, seeded);

            var studentAnswers = h.Security.Answers
                .Where(a => a.AccountType == RecoveryAccountTypes.User && a.UserId == Harness.StudentId)
                .ToList();
            Assert.Equal(3, studentAnswers.Count);
            Assert.All(studentAnswers, a => Assert.True(a.IsTemporary));
            Assert.All(studentAnswers, a => Assert.True(BCrypt.Net.BCrypt.Verify("test", a.AnswerHash)));

            var orgAnswers = h.Security.Answers
                .Where(a => a.AccountType == RecoveryAccountTypes.Organization && a.OrganizationId == Harness.OrganizationId)
                .ToList();
            Assert.Equal(3, orgAnswers.Count);
            Assert.All(orgAnswers, a => Assert.True(a.IsTemporary));

            // Running again must not add more rows.
            Assert.Equal(0, seeder.Seed());
            Assert.Equal(6, h.Security.Answers.Count);
        }

        [Fact]
        public void StudentWithRealAnswers_ResetsImmediately()
        {
            var h = Harness.Create(this);
            h.AddAnswers(RecoveryAccountTypes.User, Harness.StudentId, null, temporary: false,
                "first pet", "blue", "milo");
            var answers = h.AnswerInputs(RecoveryAccountTypes.User, Harness.StudentId, null,
                "First Pet", "BLUE", "milo");

            var result = h.Reset.SubmitReset(RecoveryAccountTypes.User, Harness.StudentId, answers,
                "NewPassword12", "NewPassword12", null);

            Assert.True(result.Success);
            Assert.False(result.RequiresApproval);
            Assert.False(string.IsNullOrWhiteSpace(result.ReferenceCode));
            Assert.Equal(PasswordManager.EncryptPassword("NewPassword12"),
                h.Users.Users.Single(u => u.Id == Harness.StudentId).PasswordHash);

            var request = Assert.Single(h.Security.ResetRequests);
            Assert.Equal(RecoveryStatuses.Completed, request.Status);
            Assert.True(request.QuestionsVerified);
        }

        [Fact]
        public void StudentWithTemporaryAnswers_WaitsForAdministrator()
        {
            var h = Harness.Create(this);
            h.AddAnswers(RecoveryAccountTypes.User, Harness.StudentId, null, temporary: true,
                "TEST", "TEST", "TEST");
            var answers = h.AnswerInputs(RecoveryAccountTypes.User, Harness.StudentId, null,
                "test", " test ", "TEST");

            var result = h.Reset.SubmitReset(RecoveryAccountTypes.User, Harness.StudentId, answers,
                "NewPassword12", "NewPassword12", null);

            Assert.True(result.Success);
            Assert.True(result.RequiresApproval);
            Assert.Equal(PasswordManager.EncryptPassword(OldPassword),
                h.Users.Users.Single(u => u.Id == Harness.StudentId).PasswordHash);

            var request = Assert.Single(h.Security.ResetRequests);
            Assert.Equal(RecoveryStatuses.Pending, request.Status);
            Assert.True(request.QuestionsVerified);
        }

        [Fact]
        public void OrganizationReset_StaysPending_UntilAdministratorApproves()
        {
            var h = Harness.Create(this);
            h.AddAnswers(RecoveryAccountTypes.Organization, null, Harness.OrganizationId, temporary: false,
                "first pet", "blue", "milo");
            var answers = h.AnswerInputs(RecoveryAccountTypes.Organization, null, Harness.OrganizationId,
                "first pet", "blue", "milo");

            var submitted = h.Reset.SubmitReset(RecoveryAccountTypes.Organization, Harness.OrganizationId, answers,
                "OrgPassword12", "OrgPassword12", null);

            Assert.True(submitted.Success);
            Assert.True(submitted.RequiresApproval);
            var organization = h.Users.Organizations.Single(o => o.Id == Harness.OrganizationId);
            Assert.Equal(PasswordManager.EncryptPassword(OldPassword), organization.PasswordHash);

            var request = Assert.Single(h.Security.ResetRequests);
            Assert.Equal(RecoveryStatuses.Pending, request.Status);

            var approved = h.Reset.Approve(request.Id, 99);

            Assert.True(approved.Success);
            Assert.Equal(PasswordManager.EncryptPassword("OrgPassword12"), organization.PasswordHash);
            Assert.Equal(RecoveryStatuses.Approved, request.Status);
            Assert.Equal(99, request.ReviewedBy);
        }

        [Fact]
        public void WrongAnswers_LockTheAccountAfterFiveAttempts()
        {
            var h = Harness.Create(this);
            h.AddAnswers(RecoveryAccountTypes.User, Harness.StudentId, null, temporary: false,
                "first pet", "blue", "milo");

            ResetSubmissionResult last = null;
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                last = h.Reset.SubmitReset(RecoveryAccountTypes.User, Harness.StudentId,
                    h.AnswerInputs(RecoveryAccountTypes.User, Harness.StudentId, null, "wrong", "wrong", "wrong"),
                    "NewPassword12", "NewPassword12", null);
            }

            Assert.NotNull(last);
            Assert.False(last.Success);
            Assert.True(last.LockedOut);

            var evenCorrect = h.Reset.SubmitReset(RecoveryAccountTypes.User, Harness.StudentId,
                h.AnswerInputs(RecoveryAccountTypes.User, Harness.StudentId, null, "first pet", "blue", "milo"),
                "NewPassword12", "NewPassword12", null);

            Assert.False(evenCorrect.Success);
            Assert.True(evenCorrect.LockedOut);
        }

        [Fact]
        public void FallbackRequest_CanBeTrackedAndRejected()
        {
            var h = Harness.Create(this);

            var submitted = h.Reset.SubmitFallbackRequest(UserLogin, UserEmail, "Fallback12", "Fallback12", "Lost my phone");

            Assert.True(submitted.Success);
            Assert.True(submitted.RequiresApproval);

            var pending = h.Reset.GetStatus(submitted.ReferenceCode, UserLogin);
            Assert.True(pending.Found);
            Assert.Equal(RecoveryStatuses.Pending, pending.Status);

            var request = Assert.Single(h.Security.ResetRequests);
            var rejected = h.Reset.Reject(request.Id, "Identity could not be verified", 99);

            Assert.True(rejected.Success);
            Assert.Equal(PasswordManager.EncryptPassword(OldPassword),
                h.Users.Users.Single(u => u.Id == Harness.StudentId).PasswordHash);

            var after = h.Reset.GetStatus(submitted.ReferenceCode, UserLogin);
            Assert.True(after.Found);
            Assert.Equal(RecoveryStatuses.Rejected, after.Status);
            Assert.Contains("Identity could not be verified", after.Message);
        }

        [Fact]
        public void AdminQueue_ListsPendingRequests_WithoutExposingPasswords()
        {
            var h = Harness.Create(this);
            h.Reset.SubmitFallbackRequest(UserLogin, UserEmail, "Fallback12", "Fallback12", "Lost my phone");

            var page = h.Reset.GetRequestsPage(null, null);

            var row = Assert.Single(page.Requests);
            Assert.Equal(RecoveryStatuses.Pending, row.Status);
            Assert.Equal(RecoveryAccountTypes.User, row.AccountType);
            Assert.False(row.QuestionsVerified);
            Assert.Equal(1, page.PendingCount);
            Assert.Equal("Test Student", row.RequesterName);
            Assert.Equal(UserLogin, row.LoginId);
        }

        [Fact]
        public void RegistrationAnswers_AreHashedAndVerifiedCaseInsensitively()
        {
            var h = Harness.Create(this);

            var saved = h.Questions.SaveRegistrationAnswers(RecoveryAccountTypes.User, Harness.StudentId,
                new List<SecurityAnswerInput>
                {
                    new SecurityAnswerInput { QuestionId = 1, Answer = "  First   Pet " },
                    new SecurityAnswerInput { QuestionId = 2, Answer = "BLUE" },
                    new SecurityAnswerInput { QuestionId = 3, Answer = "Milo" }
                });

            Assert.True(saved.Success);
            Assert.Equal(3, h.Security.Answers.Count);
            Assert.All(h.Security.Answers, a => Assert.False(a.IsTemporary));
            Assert.All(h.Security.Answers, a => Assert.StartsWith("$2", a.AnswerHash));

            var verified = h.Questions.VerifyAnswers(RecoveryAccountTypes.User, Harness.StudentId,
                new List<SecurityAnswerInput>
                {
                    new SecurityAnswerInput { QuestionId = 1, Answer = "first pet" },
                    new SecurityAnswerInput { QuestionId = 2, Answer = "blue" },
                    new SecurityAnswerInput { QuestionId = 3, Answer = "milo" }
                });

            Assert.True(verified);
        }

        [Fact]
        public void RecoveryAnswers_RequireThreeDistinctQuestions()
        {
            var h = Harness.Create(this);

            var tooFew = h.Questions.ValidateAnswers(new List<SecurityAnswerInput>
            {
                new SecurityAnswerInput { QuestionId = 1, Answer = "one" },
                new SecurityAnswerInput { QuestionId = 2, Answer = "two" }
            });

            Assert.False(tooFew.Success);

            var duplicate = h.Questions.ValidateAnswers(new List<SecurityAnswerInput>
            {
                new SecurityAnswerInput { QuestionId = 1, Answer = "one" },
                new SecurityAnswerInput { QuestionId = 1, Answer = "two" },
                new SecurityAnswerInput { QuestionId = 3, Answer = "three" }
            });

            Assert.False(duplicate.Success);
            Assert.True(duplicate.Errors.ContainsKey("Answers[1].QuestionId"));
        }

        private sealed class Harness
        {
            public const int StudentId = 7;
            public const int OrganizationId = 3;

            public FakeUserRepository Users { get; } = new FakeUserRepository();
            public FakeSecurityQuestionRepository Security { get; } = new FakeSecurityQuestionRepository();
            public FakeNotificationRepository Notifications { get; } = new FakeNotificationRepository();
            public SecurityQuestionService Questions { get; }
            public PasswordResetService Reset { get; }

            private Harness()
            {
                Questions = new SecurityQuestionService(Users, Security);
                Reset = new PasswordResetService(Users, Security, Questions, Notifications);

                for (var i = 1; i <= 5; i++)
                {
                    Security.Questions.Add(new SecurityQuestion
                    {
                        Id = i,
                        Code = $"question_{i}",
                        QuestionText = $"Question {i}?",
                        IsActive = true,
                        SortOrder = i * 10,
                        CreatedTime = DateTime.Now,
                        UpdatedTime = DateTime.Now
                    });
                }

                Users.Users.Add(new User
                {
                    Id = StudentId,
                    UserId = "Student",
                    StudentNumber = UserLogin,
                    FirstName = "Test",
                    LastName = "Student",
                    Email = UserEmail,
                    PasswordHash = PasswordManager.EncryptPassword(OldPassword),
                    Status = "Active"
                });

                Users.Organizations.Add(new Organization
                {
                    Id = OrganizationId,
                    OrganizationId = OrgLogin,
                    Name = "Test Organization",
                    Course = "BS Information Technology",
                    ContactEmail = OrgEmail,
                    PasswordHash = PasswordManager.EncryptPassword(OldPassword),
                    Status = "Active"
                });
            }

            public static Harness Create(PasswordResetTests owner) => new Harness();

            public void AddAnswers(string accountType, int? userId, int? organizationId, bool temporary, params string[] values)
            {
                var questions = Security.Questions.OrderBy(q => q.SortOrder).Take(values.Length).ToList();
                var rows = new List<AccountSecurityAnswer>();
                for (var i = 0; i < values.Length; i++)
                {
                    rows.Add(new AccountSecurityAnswer
                    {
                        AccountType = accountType,
                        UserId = userId,
                        OrganizationId = organizationId,
                        QuestionId = questions[i].Id,
                        AnswerHash = BCrypt.Net.BCrypt.HashPassword(Questions.NormalizeAnswer(values[i])),
                        Position = i + 1,
                        IsTemporary = temporary,
                        CreatedTime = DateTime.Now,
                        UpdatedTime = DateTime.Now
                    });
                }
                Security.AddAnswers(rows);
            }

            public List<SecurityAnswerInput> AnswerInputs(string accountType, int? userId, int? organizationId, params string[] values)
            {
                var stored = Security.Answers
                    .Where(a => string.Equals(a.AccountType, accountType, StringComparison.OrdinalIgnoreCase)
                                && (accountType == RecoveryAccountTypes.Organization
                                    ? a.OrganizationId == organizationId
                                    : a.UserId == userId))
                    .OrderBy(a => a.Position)
                    .ToList();

                return stored.Select((a, i) => new SecurityAnswerInput
                {
                    QuestionId = a.QuestionId,
                    Answer = i < values.Length ? values[i] : null
                }).ToList();
            }
        }
    }
}
