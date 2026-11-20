using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Security;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// One-time (idempotent) backfill for accounts created before security questions existed.
    /// Every missing account receives the first three curated questions with the answer "TEST",
    /// hashed with BCrypt, and is marked temporary so the UI can prompt the user to replace them.
    /// </summary>
    public class LegacyRecoveryAnswerSeeder
    {
        private const string TemporaryAnswer = "TEST";

        private readonly IUserRepository _users;
        private readonly ISecurityQuestionRepository _security;
        private readonly IAuditService _audit;
        private readonly ILogger<LegacyRecoveryAnswerSeeder> _logger;

        public LegacyRecoveryAnswerSeeder(
            IUserRepository users,
            ISecurityQuestionRepository security,
            IAuditService audit,
            ILogger<LegacyRecoveryAnswerSeeder> logger)
        {
            _users = users;
            _security = security;
            _audit = audit;
            _logger = logger;
        }

        public int Seed()
        {
            var questions = _security.GetQuestions()
                .Where(q => q.IsActive)
                .OrderBy(q => q.SortOrder)
                .ThenBy(q => q.QuestionText)
                .ToList();

            var userQuestions = questions
                .Where(q => q.Code == null || !q.Code.StartsWith("org_", StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();
            var orgSpecific = questions
                .Where(q => q.Code != null && q.Code.StartsWith("org_", StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();
            var orgQuestions = (orgSpecific.Count >= SecurityQuestionService.MinimumQuestions ? orgSpecific : userQuestions)
                .ToList();

            if (questions.Count < SecurityQuestionService.MinimumQuestions)
            {
                _logger?.LogWarning("Recovery-answer backfill skipped: fewer than {Count} active security questions exist.",
                    SecurityQuestionService.MinimumQuestions);
                return 0;
            }

            // The answer is a known temporary value, so one salted hash can be shared safely
            // and avoids paying the BCrypt cost once per seeded row.
            var temporaryHash = BCrypt.Net.BCrypt.HashPassword(TemporaryAnswer.ToLowerInvariant());
            var seededAccounts = 0;

            foreach (var user in _users.GetUsers().Where(u => u.UserId == "Student").ToList())
            {
                if (FillGaps(RecoveryAccountTypes.User, user.Id, null, userQuestions, temporaryHash))
                {
                    seededAccounts++;
                }
            }

            foreach (var organization in _users.GetOrganizations().ToList())
            {
                if (FillGaps(RecoveryAccountTypes.Organization, null, organization.Id, orgQuestions, temporaryHash))
                {
                    seededAccounts++;
                }
            }

            if (seededAccounts > 0)
            {
                _audit?.Record("Security", "Recovery answers initialized", 0,
                    $"Temporary recovery answers were initialized for {seededAccounts} existing account(s). Users are prompted to replace them.",
                    null);
                _logger?.LogInformation("Initialized temporary recovery answers for {Count} existing account(s).", seededAccounts);
            }

            return seededAccounts;
        }

        private bool FillGaps(string accountType, int? userId, int? organizationId, IList<SecurityQuestion> questions, string temporaryHash)
        {
            var existing = accountType == RecoveryAccountTypes.User
                ? _security.GetAnswers()
                    .Where(a => a.AccountType == RecoveryAccountTypes.User && a.UserId == userId)
                    .ToList()
                : _security.GetAnswers()
                    .Where(a => a.AccountType == RecoveryAccountTypes.Organization && a.OrganizationId == organizationId)
                    .ToList();

            var allowedIds = questions.Select(q => q.Id).ToHashSet();
            var mismatchedTemp = existing.Where(a => a.IsTemporary && !allowedIds.Contains(a.QuestionId)).ToList();
            if (mismatchedTemp.Count > 0)
            {
                _security.RemoveAnswers(mismatchedTemp);
                existing = existing.Except(mismatchedTemp).ToList();
            }

            if (existing.Count >= SecurityQuestionService.MinimumQuestions)
            {
                return false;
            }

            var used = existing.Select(a => a.QuestionId).ToHashSet();
            var needed = SecurityQuestionService.MinimumQuestions - existing.Count;
            var available = questions.Where(q => !used.Contains(q.Id)).Take(needed).ToList();
            if (available.Count < needed)
            {
                return false;
            }

            var now = DateTime.Now;
            var rows = new List<AccountSecurityAnswer>();
            var position = existing.Count + 1;
            foreach (var question in available)
            {
                rows.Add(new AccountSecurityAnswer
                {
                    AccountType = accountType,
                    UserId = userId,
                    OrganizationId = organizationId,
                    QuestionId = question.Id,
                    AnswerHash = temporaryHash,
                    Position = position++,
                    IsTemporary = true,
                    CreatedTime = now,
                    UpdatedTime = now
                });
            }

            _security.AddAnswers(rows);
            return true;
        }
    }
}
