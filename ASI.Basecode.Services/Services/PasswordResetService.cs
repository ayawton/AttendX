using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// Forgotten-password flow. Students who answer their real recovery questions are reset immediately;
    /// students with temporary answers and all organizations go through the administrator queue.
    /// </summary>
    public class PasswordResetService : IPasswordResetService
    {
        private const int LockoutThreshold = 5;
        private const int LockoutMinutes = 30;
        private const int RequestLifetimeHours = 48;
        private const int ReferenceLength = 10;
        private const string ReferenceAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private readonly IUserRepository _users;
        private readonly ISecurityQuestionRepository _security;
        private readonly ISecurityQuestionService _questions;
        private readonly INotificationRepository _notifications;
        private readonly IAuditService _audit;

        public PasswordResetService(
            IUserRepository users,
            ISecurityQuestionRepository security,
            ISecurityQuestionService questions,
            INotificationRepository notifications = null,
            IAuditService audit = null)
        {
            _users = users;
            _security = security;
            _questions = questions;
            _notifications = notifications;
            _audit = audit;
        }

        // ------------------------------------------------------------ public flow

        public ResetIdentityResult Identify(string loginId, string email)
        {
            var result = new ResetIdentityResult();
            var login = (loginId ?? string.Empty).Trim();
            var mail = (email ?? string.Empty).Trim();
            if (login.Length == 0 || mail.Length == 0)
            {
                return result;
            }

            var account = FindAccountByLogin(login);
            if (account == null || !string.Equals(account.Email ?? string.Empty, mail, StringComparison.OrdinalIgnoreCase))
            {
                return result;
            }

            var now = DateTime.Now;
            var lockState = GetLockState(account.AccountType, account.AccountId, now);

            result.Found = true;
            result.AccountType = account.AccountType;
            result.AccountId = account.AccountId;
            result.DisplayName = account.DisplayName;
            result.LoginId = account.LoginId;
            result.Email = account.Email;
            result.Status = account.Status;
            result.HasQuestions = _questions.HasQuestions(account.AccountType, account.AccountId);
            result.UsesTemporaryAnswers = _questions.HasTemporaryAnswers(account.AccountType, account.AccountId);
            result.IsLockedOut = lockState.Locked;
            result.LockedUntil = lockState.Until;

            if (!string.Equals(account.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                result.CanUseQuestions = false;
                result.Message = "This account is not active. Contact the administrator.";
            }
            else if (!account.CanUseQuestions)
            {
                result.CanUseQuestions = false;
                result.Message = "This account does not use security questions. Submit an administrator request below.";
            }
            else if (lockState.Locked)
            {
                result.CanUseQuestions = false;
                result.Message = $"Too many incorrect answers. Try again after {lockState.Until:MMM d, h:mm tt}, or submit an administrator request below.";
            }
            else if (!result.HasQuestions)
            {
                result.CanUseQuestions = false;
                result.Message = "No recovery questions are set on this account. Submit an administrator request below.";
            }
            else
            {
                result.CanUseQuestions = true;
            }

            return result;
        }

        public IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId)
        {
            return _questions.GetChallenge(accountType, accountId);
        }

        public IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId, IList<int> questionIds)
        {
            return _questions.GetChallenge(accountType, accountId, questionIds);
        }

        public ResetSubmissionResult SubmitReset(string accountType, int accountId, IList<SecurityAnswerInput> answers,
            string newPassword, string confirmPassword, string note)
        {
            var account = FindAccount(accountType, accountId);
            if (account == null)
            {
                return Fail("We could not find your account.");
            }
            if (!string.Equals(account.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return Fail("This account is not active. Contact the administrator.");
            }

            var now = DateTime.Now;
            var lockState = GetLockState(account.AccountType, account.AccountId, now);
            if (lockState.Locked)
            {
                return new ResetSubmissionResult
                {
                    Success = false,
                    LockedOut = true,
                    Error = $"Too many incorrect answers. Try again after {lockState.Until:MMM d, h:mm tt}, or submit an administrator request."
                };
            }

            if (!_questions.VerifyAnswers(account.AccountType, account.AccountId, answers))
            {
                RegisterFailure(account.AccountType, account.AccountId, now);
                var after = GetLockState(account.AccountType, account.AccountId, now);
                return new ResetSubmissionResult
                {
                    Success = false,
                    LockedOut = after.Locked,
                    Error = after.Locked
                        ? $"One or more answers are incorrect. Too many attempts; try again after {after.Until:MMM d, h:mm tt} or submit an administrator request."
                        : "One or more answers are incorrect. Please try again."
                };
            }

            ResetFailures(account.AccountType, account.AccountId, now);

            var passwordError = ValidatePassword(newPassword, confirmPassword);
            if (passwordError != null)
            {
                return Fail(passwordError);
            }

            // Organizations always need an administrator. Students whose answers are still the
            // seeded temporary ones ("TEST") also go through approval until they set real answers.
            var requiresApproval = account.AccountType == RecoveryAccountTypes.Organization
                                   || !account.CanUseQuestions
                                   || _questions.HasTemporaryAnswers(account.AccountType, account.AccountId);

            var request = CreateRequest(account, newPassword, note, questionsVerified: true,
                status: requiresApproval ? RecoveryStatuses.Pending : RecoveryStatuses.Completed, now);

            if (requiresApproval)
            {
                _audit?.Record("Security", "Password reset requested", account.AccountId,
                    $"{account.Label} {account.DisplayName} ({account.LoginId}) requested a password reset after answering the security questions. Reference {request.ReferenceCode}.",
                    null, account.LoginId);

                return new ResetSubmissionResult
                {
                    Success = true,
                    RequiresApproval = true,
                    ReferenceCode = request.ReferenceCode,
                    Message = account.AccountType == RecoveryAccountTypes.Organization
                        ? "Your answers were verified. An administrator must approve the reset before the new password works."
                        : "Your answers are still temporary. An administrator must approve the reset before the new password works. Update your recovery questions after signing in."
                };
            }

            var user = _users.GetUsers().FirstOrDefault(u => u.Id == account.AccountId);
            if (user == null)
            {
                return Fail("We could not find your account.");
            }

            user.PasswordHash = PasswordManager.EncryptPassword(newPassword);
            user.UpdatedBy = user.Id;
            user.UpdatedTime = now;
            _users.UpdateUser(user);

            _audit?.Record("Security", "Password reset completed", user.Id,
                $"Student {account.DisplayName} ({account.LoginId}) reset their password after answering the security questions. Reference {request.ReferenceCode}.",
                user.Id);

            return new ResetSubmissionResult
            {
                Success = true,
                RequiresApproval = false,
                ReferenceCode = request.ReferenceCode,
                Message = "Your password was changed. You can sign in with the new password now."
            };
        }

        public ResetSubmissionResult SubmitFallbackRequest(string loginId, string email, string newPassword,
            string confirmPassword, string note)
        {
            var account = FindAccountByLogin(loginId);
            if (account == null || !string.Equals(account.Email ?? string.Empty, (email ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Fail("We could not submit the request. Check your details and try again, or contact the administrator.");
            }
            if (!string.Equals(account.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return Fail("This account is not active. Contact the administrator.");
            }

            var passwordError = ValidatePassword(newPassword, confirmPassword);
            if (passwordError != null)
            {
                return Fail(passwordError);
            }

            var now = DateTime.Now;
            var request = CreateRequest(account, newPassword, note, questionsVerified: false,
                status: RecoveryStatuses.Pending, now);

            _audit?.Record("Security", "Password reset requested", account.AccountId,
                $"{account.Label} {account.DisplayName} ({account.LoginId}) requested an administrator-assisted password reset. Reference {request.ReferenceCode}.",
                null, account.LoginId);

            return new ResetSubmissionResult
            {
                Success = true,
                RequiresApproval = true,
                ReferenceCode = request.ReferenceCode,
                Message = "Your request was submitted. An administrator will verify your identity before the new password works."
            };
        }

        public ResetStatusResult GetStatus(string referenceCode, string loginId)
        {
            var code = (referenceCode ?? string.Empty).Trim().ToUpperInvariant();
            var login = (loginId ?? string.Empty).Trim();
            if (code.Length == 0 || login.Length == 0)
            {
                return new ResetStatusResult { Found = false };
            }

            var request = _security.GetResetRequests()
                .Where(r => r.ReferenceCode != null && r.ReferenceCode.ToUpper() == code)
                .OrderByDescending(r => r.Id)
                .FirstOrDefault();

            if (request == null)
            {
                return new ResetStatusResult { Found = false };
            }

            var account = FindAccount(request.AccountType, request.UserId ?? request.OrganizationId ?? 0);
            if (account == null || !string.Equals(account.LoginId, login, StringComparison.OrdinalIgnoreCase))
            {
                return new ResetStatusResult { Found = false };
            }

            ExpireIfNeeded(request, DateTime.Now);
            return new ResetStatusResult
            {
                Found = true,
                AccountType = request.AccountType,
                ReferenceCode = request.ReferenceCode,
                Status = request.Status,
                RequestedTime = request.RequestedTime,
                ExpiresTime = request.ExpiresTime,
                ReviewedTime = request.ReviewedTime,
                ReviewNote = request.ReviewNote,
                Message = StatusMessage(request)
            };
        }

        // ------------------------------------------------------------ admin queue

        public AdminResetRequestsPageViewModel GetRequestsPage(string query, string status)
        {
            ExpireStaleRequests();

            var all = _security.GetResetRequests()
                .OrderByDescending(r => r.RequestedTime)
                .ThenByDescending(r => r.Id)
                .ToList();

            var organizations = _users.GetOrganizations().ToList();
            var memberships = _users.GetOrganizationMembers()
                .Where(m => m.Status == "Active")
                .ToList();
            var users = _users.GetUsers().ToList();

            IEnumerable<PasswordResetRequest> filtered = all;

            if (!string.IsNullOrWhiteSpace(status))
            {
                var wanted = status.Trim();
                filtered = filtered.Where(r => string.Equals(r.Status, wanted, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim();
                filtered = filtered.Where(r =>
                {
                    var account = FindAccount(r.AccountType, r.UserId ?? r.OrganizationId ?? 0);
                    return account != null &&
                           (Contains(account.DisplayName, q) || Contains(account.LoginId, q) ||
                            Contains(account.Email, q) || Contains(r.ReferenceCode, q));
                });
            }

            var rows = filtered.Select(r =>
            {
                var account = FindAccount(r.AccountType, r.UserId ?? r.OrganizationId ?? 0);
                var organizationName = account != null && account.AccountType == RecoveryAccountTypes.User
                    ? memberships.Where(m => m.UserId == account.AccountId)
                        .Select(m => organizations.FirstOrDefault(o => o.Id == m.OrganizationId)?.Name)
                        .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                    : null;
                var reviewer = r.ReviewedByNavigation ?? users.FirstOrDefault(u => u.Id == r.ReviewedBy);

                return new AdminResetRequestRowViewModel
                {
                    Id = r.Id,
                    ReferenceCode = r.ReferenceCode,
                    AccountType = r.AccountType,
                    AccountTypeLabel = RecoveryAccountTypes.Label(r.AccountType),
                    RequesterName = account?.DisplayName ?? "Unknown account",
                    LoginId = account?.LoginId,
                    Email = account?.Email,
                    OrganizationName = organizationName,
                    RequestedTime = r.RequestedTime,
                    ExpiresTime = r.ExpiresTime,
                    Status = r.Status,
                    QuestionsVerified = r.QuestionsVerified,
                    RequestNote = r.RequestNote,
                    ReviewedByName = reviewer != null
                        ? $"{reviewer.FirstName} {reviewer.LastName}".Trim()
                        : null,
                    ReviewedTime = r.ReviewedTime,
                    ReviewNote = r.ReviewNote
                };
            })
            .OrderByDescending(r => r.IsPending)
            .ThenByDescending(r => r.RequestedTime)
            .ToList();

            return new AdminResetRequestsPageViewModel
            {
                Requests = rows,
                Query = query,
                StatusFilter = status,
                PendingCount = all.Count(r => string.Equals(r.Status, RecoveryStatuses.Pending, StringComparison.OrdinalIgnoreCase)),
                ApprovedCount = all.Count(r => string.Equals(r.Status, RecoveryStatuses.Approved, StringComparison.OrdinalIgnoreCase)
                                              || string.Equals(r.Status, RecoveryStatuses.Completed, StringComparison.OrdinalIgnoreCase)),
                RejectedCount = all.Count(r => string.Equals(r.Status, RecoveryStatuses.Rejected, StringComparison.OrdinalIgnoreCase))
            };
        }

        public int GetPendingCount()
        {
            return _security.GetResetRequests().Count(r => r.Status == RecoveryStatuses.Pending);
        }

        public ServiceResult Approve(int requestId, int adminId)
        {
            var request = _security.GetResetRequests().FirstOrDefault(r => r.Id == requestId);
            if (request == null)
            {
                return ServiceResult.Fail("That password reset request no longer exists.");
            }
            if (!string.Equals(request.Status, RecoveryStatuses.Pending, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult.Fail("That request was already handled.");
            }
            if (request.ExpiresTime <= DateTime.Now)
            {
                request.Status = RecoveryStatuses.Expired;
                request.UpdatedTime = DateTime.Now;
                _security.UpdateResetRequest(request);
                return ServiceResult.Fail("That request has expired. Ask the user to submit a new one.");
            }

            var account = FindAccount(request.AccountType, request.UserId ?? request.OrganizationId ?? 0);
            if (account == null)
            {
                return ServiceResult.Fail("The account for this request no longer exists.");
            }
            if (!string.Equals(account.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult.Fail("The account is not active. Activate it before approving a password reset.");
            }

            var now = DateTime.Now;
            if (request.AccountType == RecoveryAccountTypes.Organization)
            {
                var org = _users.GetOrganizations().FirstOrDefault(o => o.Id == account.AccountId);
                if (org == null)
                {
                    return ServiceResult.Fail("The organization for this request no longer exists.");
                }
                org.PasswordHash = request.ProposedPassword;
                org.UpdatedBy = adminId > 0 ? adminId : (int?)null;
                org.UpdatedTime = now;
                _users.UpdateOrganization(org);
            }
            else
            {
                var user = _users.GetUsers().FirstOrDefault(u => u.Id == account.AccountId);
                if (user == null)
                {
                    return ServiceResult.Fail("The user for this request no longer exists.");
                }
                user.PasswordHash = request.ProposedPassword;
                user.UpdatedBy = adminId > 0 ? adminId : (int?)null;
                user.UpdatedTime = now;
                _users.UpdateUser(user);
            }

            request.Status = RecoveryStatuses.Approved;
            request.ReviewedBy = adminId > 0 ? adminId : (int?)null;
            request.ReviewedTime = now;
            request.UpdatedTime = now;
            _security.UpdateResetRequest(request);

            _audit?.Record("Security", "Password reset approved", account.AccountId,
                $"{account.Label} {account.DisplayName} ({account.LoginId}) password reset was approved. Reference {request.ReferenceCode}.",
                adminId > 0 ? adminId : (int?)null);

            Notify(account, request, "Password reset approved",
                "Your password reset was approved. Sign in with the new password you chose.", now);

            return ServiceResult.Ok($"Password reset for {account.DisplayName} was approved.");
        }

        public ServiceResult Reject(int requestId, string reason, int adminId)
        {
            var request = _security.GetResetRequests().FirstOrDefault(r => r.Id == requestId);
            if (request == null)
            {
                return ServiceResult.Fail("That password reset request no longer exists.");
            }
            if (!string.Equals(request.Status, RecoveryStatuses.Pending, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult.Fail("That request was already handled.");
            }

            var note = (reason ?? string.Empty).Trim();
            if (note.Length < 2)
            {
                return ServiceResult.Fail("Enter a reason for rejecting the request.");
            }
            if (note.Length > 500)
            {
                return ServiceResult.Fail("The rejection reason must be 500 characters or fewer.");
            }

            var account = FindAccount(request.AccountType, request.UserId ?? request.OrganizationId ?? 0);
            var now = DateTime.Now;

            request.Status = RecoveryStatuses.Rejected;
            request.ReviewedBy = adminId > 0 ? adminId : (int?)null;
            request.ReviewedTime = now;
            request.ReviewNote = note;
            request.UpdatedTime = now;
            _security.UpdateResetRequest(request);

            _audit?.Record("Security", "Password reset rejected", account?.AccountId ?? 0,
                $"{account?.Label ?? "Account"} {account?.DisplayName} ({account?.LoginId}) password reset was rejected. Reference {request.ReferenceCode}. Reason: {note}",
                adminId > 0 ? adminId : (int?)null);

            if (account != null)
            {
                Notify(account, request, "Password reset rejected",
                    $"Your password reset request was rejected. Reason: {note}", now);
            }

            return ServiceResult.Ok("The password reset request was rejected.");
        }

        public void SupersedePendingFor(string accountType, int accountId)
        {
            var pending = _security.GetResetRequests()
                .Where(r => r.Status == RecoveryStatuses.Pending)
                .ToList()
                .Where(r => SameAccount(r, accountType, accountId))
                .ToList();

            var now = DateTime.Now;
            foreach (var request in pending)
            {
                request.Status = RecoveryStatuses.Superseded;
                request.UpdatedTime = now;
                _security.UpdateResetRequest(request);
            }
        }

        // ------------------------------------------------------------ helpers

        private void Notify(AccountInfo account, PasswordResetRequest request, string title, string message, DateTime now)
        {
            if (_notifications == null || account.AccountType != RecoveryAccountTypes.User)
            {
                return;
            }

            _notifications.Add(new Notification
            {
                UserId = account.AccountId,
                EventId = null,
                Type = "Security",
                Title = title,
                Message = message,
                IsRead = false,
                CreatedTime = now,
                UpdatedTime = now
            });
        }

        private PasswordResetRequest CreateRequest(AccountInfo account, string newPassword, string note, bool questionsVerified, string status, DateTime now)
        {
            var pending = _security.GetResetRequests()
                .Where(r => r.Status == RecoveryStatuses.Pending)
                .ToList()
                .Where(r => SameAccount(r, account.AccountType, account.AccountId))
                .ToList();

            foreach (var old in pending)
            {
                old.Status = RecoveryStatuses.Superseded;
                old.UpdatedTime = now;
                _security.UpdateResetRequest(old);
            }

            var request = new PasswordResetRequest
            {
                AccountType = account.AccountType,
                UserId = account.AccountType == RecoveryAccountTypes.User ? account.AccountId : (int?)null,
                OrganizationId = account.AccountType == RecoveryAccountTypes.Organization ? account.AccountId : (int?)null,
                ProposedPassword = PasswordManager.EncryptPassword(newPassword),
                QuestionsVerified = questionsVerified,
                ReferenceCode = NewReferenceCode(),
                Status = status,
                RequestNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                RequestedTime = now,
                ExpiresTime = now.AddHours(RequestLifetimeHours),
                ReviewedTime = string.Equals(status, RecoveryStatuses.Completed, StringComparison.OrdinalIgnoreCase) ? now : (DateTime?)null,
                CreatedTime = now,
                UpdatedTime = now
            };

            _security.AddResetRequest(request);
            return request;
        }

        private void ExpireStaleRequests()
        {
            var now = DateTime.Now;
            var stale = _security.GetResetRequests()
                .Where(r => r.Status == RecoveryStatuses.Pending && r.ExpiresTime <= now)
                .ToList();

            foreach (var request in stale)
            {
                request.Status = RecoveryStatuses.Expired;
                request.UpdatedTime = now;
                _security.UpdateResetRequest(request);
            }
        }

        private void ExpireIfNeeded(PasswordResetRequest request, DateTime now)
        {
            if (string.Equals(request.Status, RecoveryStatuses.Pending, StringComparison.OrdinalIgnoreCase)
                && request.ExpiresTime <= now)
            {
                request.Status = RecoveryStatuses.Expired;
                request.UpdatedTime = now;
                _security.UpdateResetRequest(request);
            }
        }

        private static string StatusMessage(PasswordResetRequest request)
        {
            switch ((request.Status ?? string.Empty).ToLowerInvariant())
            {
                case "pending":
                    return "Waiting for administrator approval.";
                case "approved":
                case "completed":
                    return "Your new password is active. You can sign in now.";
                case "rejected":
                    return string.IsNullOrWhiteSpace(request.ReviewNote)
                        ? "Your request was rejected. Your old password still works."
                        : $"Your request was rejected. Reason: {request.ReviewNote}. Your old password still works.";
                case "expired":
                    return "This request expired. Submit a new request.";
                case "superseded":
                    return "A newer request replaced this one.";
                case "cancelled":
                    return "This request was cancelled.";
                default:
                    return "This request is no longer active.";
            }
        }

        private AccountInfo FindAccountByLogin(string loginId)
        {
            var key = (loginId ?? string.Empty).Trim();
            if (key.Length == 0)
            {
                return null;
            }

            var normalized = key.ToUpperInvariant();
            var user = _users.GetUsers()
                .FirstOrDefault(u => u.StudentNumber != null && u.StudentNumber.ToUpper() == normalized);
            if (user != null)
            {
                return new AccountInfo
                {
                    AccountType = RecoveryAccountTypes.User,
                    AccountId = user.Id,
                    LoginId = user.StudentNumber,
                    Email = user.Email,
                    Status = user.Status,
                    DisplayName = $"{user.FirstName} {user.LastName}".Trim(),
                    Label = "Student",
                    CanUseQuestions = string.Equals(user.UserId, "Student", StringComparison.OrdinalIgnoreCase)
                };
            }

            var org = _users.GetOrganizations()
                .FirstOrDefault(o => o.OrganizationId != null && o.OrganizationId.ToUpper() == normalized);
            if (org != null)
            {
                return new AccountInfo
                {
                    AccountType = RecoveryAccountTypes.Organization,
                    AccountId = org.Id,
                    LoginId = org.OrganizationId,
                    Email = org.ContactEmail,
                    Status = org.Status,
                    DisplayName = org.Name,
                    Label = "Organization",
                    CanUseQuestions = true
                };
            }

            return null;
        }

        private AccountInfo FindAccount(string accountType, int accountId)
        {
            if (accountId <= 0)
            {
                return null;
            }

            if (string.Equals(accountType, RecoveryAccountTypes.Organization, StringComparison.OrdinalIgnoreCase))
            {
                var org = _users.GetOrganizations().FirstOrDefault(o => o.Id == accountId);
                return org == null
                    ? null
                    : new AccountInfo
                    {
                        AccountType = RecoveryAccountTypes.Organization,
                        AccountId = org.Id,
                        LoginId = org.OrganizationId,
                        Email = org.ContactEmail,
                        Status = org.Status,
                        DisplayName = org.Name,
                        Label = "Organization",
                        CanUseQuestions = true
                    };
            }

            var user = _users.GetUsers().FirstOrDefault(u => u.Id == accountId);
            return user == null
                ? null
                : new AccountInfo
                {
                    AccountType = RecoveryAccountTypes.User,
                    AccountId = user.Id,
                    LoginId = user.StudentNumber,
                    Email = user.Email,
                    Status = user.Status,
                    DisplayName = $"{user.FirstName} {user.LastName}".Trim(),
                    Label = "Student",
                    CanUseQuestions = string.Equals(user.UserId, "Student", StringComparison.OrdinalIgnoreCase)
                };
        }

        private static bool SameAccount(PasswordResetRequest request, string accountType, int accountId)
        {
            return string.Equals(request.AccountType, accountType, StringComparison.OrdinalIgnoreCase)
                   && (accountType == RecoveryAccountTypes.Organization
                       ? request.OrganizationId == accountId
                       : request.UserId == accountId);
        }

        private (bool Locked, DateTime Until) GetLockState(string accountType, int accountId, DateTime now)
        {
            var attempt = FindAttempt(accountType, accountId);
            if (attempt?.LockedUntil == null)
            {
                return (false, DateTime.MinValue);
            }
            if (attempt.LockedUntil > now)
            {
                return (true, attempt.LockedUntil.Value);
            }

            attempt.LockedUntil = null;
            attempt.FailedCount = 0;
            attempt.UpdatedTime = now;
            _security.UpdateAttempt(attempt);
            return (false, DateTime.MinValue);
        }

        private void RegisterFailure(string accountType, int accountId, DateTime now)
        {
            var attempt = FindAttempt(accountType, accountId);
            if (attempt == null)
            {
                attempt = new PasswordResetAttempt
                {
                    AccountType = accountType,
                    UserId = accountType == RecoveryAccountTypes.User ? accountId : (int?)null,
                    OrganizationId = accountType == RecoveryAccountTypes.Organization ? accountId : (int?)null,
                    FailedCount = 1,
                    UpdatedTime = now
                };
                if (attempt.FailedCount >= LockoutThreshold)
                {
                    attempt.LockedUntil = now.AddMinutes(LockoutMinutes);
                }
                _security.AddAttempt(attempt);
                return;
            }

            if (attempt.LockedUntil.HasValue && attempt.LockedUntil <= now)
            {
                attempt.FailedCount = 0;
                attempt.LockedUntil = null;
            }

            attempt.FailedCount++;
            if (attempt.FailedCount >= LockoutThreshold)
            {
                attempt.LockedUntil = now.AddMinutes(LockoutMinutes);
            }
            attempt.UpdatedTime = now;
            _security.UpdateAttempt(attempt);
        }

        private void ResetFailures(string accountType, int accountId, DateTime now)
        {
            var attempt = FindAttempt(accountType, accountId);
            if (attempt == null)
            {
                return;
            }

            attempt.FailedCount = 0;
            attempt.LockedUntil = null;
            attempt.UpdatedTime = now;
            _security.UpdateAttempt(attempt);
        }

        private PasswordResetAttempt FindAttempt(string accountType, int accountId)
        {
            return _security.GetAttempts().FirstOrDefault(a =>
                a.AccountType == accountType
                && (accountType == RecoveryAccountTypes.Organization
                    ? a.OrganizationId == accountId
                    : a.UserId == accountId));
        }

        private string NewReferenceCode()
        {
            for (var tries = 0; tries < 10; tries++)
            {
                var chars = new char[ReferenceLength];
                for (var i = 0; i < chars.Length; i++)
                {
                    chars[i] = ReferenceAlphabet[RandomNumberGenerator.GetInt32(ReferenceAlphabet.Length)];
                }

                var code = new string(chars);
                if (!_security.GetResetRequests().Any(r => r.ReferenceCode == code))
                {
                    return code;
                }
            }

            return Guid.NewGuid().ToString("N").Substring(0, ReferenceLength).ToUpperInvariant();
        }

        private static string ValidatePassword(string newPassword, string confirmPassword)
        {
            var password = newPassword ?? string.Empty;
            if (password.Length < 8)
            {
                return "Use at least 8 characters.";
            }
            if (password.Length > 100)
            {
                return "Password must be 100 characters or fewer.";
            }
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            {
                return "Password must contain at least one letter and one number.";
            }
            if (!string.Equals(password, confirmPassword ?? string.Empty, StringComparison.Ordinal))
            {
                return "The passwords do not match.";
            }
            return null;
        }

        private static bool Contains(string source, string term)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static ResetSubmissionResult Fail(string message)
        {
            return new ResetSubmissionResult { Success = false, Error = message };
        }

        private sealed class AccountInfo
        {
            public string AccountType { get; set; }
            public int AccountId { get; set; }
            public string LoginId { get; set; }
            public string Email { get; set; }
            public string Status { get; set; }
            public string DisplayName { get; set; }
            public string Label { get; set; }
            public bool CanUseQuestions { get; set; }
        }
    }
}
