using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// Curated security questions: validation, BCrypt hashing, setup and challenge verification.
    /// Answers are normalized (trimmed, lower-cased, whitespace collapsed) and never returned to a view.
    /// </summary>
    public class SecurityQuestionService : ISecurityQuestionService
    {
        public const int MinimumQuestions = 3;
        public const int MaximumQuestions = 5;
        private const int MinimumAnswerLength = 2;
        private const int MaximumAnswerLength = 100;

        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        private readonly IUserRepository _users;
        private readonly ISecurityQuestionRepository _security;
        private readonly IAuditService _audit;

        public SecurityQuestionService(IUserRepository users, ISecurityQuestionRepository security, IAuditService audit = null)
        {
            _users = users;
            _security = security;
            _audit = audit;
        }

        public IList<SecurityQuestionOption> GetCatalog(string accountType = null)
        {
            var all = _security.GetQuestions()
                .Where(q => q.IsActive)
                .OrderBy(q => q.SortOrder)
                .ThenBy(q => q.QuestionText)
                .ToList();

            var isOrg = string.Equals(accountType, RecoveryAccountTypes.Organization, StringComparison.OrdinalIgnoreCase);
            var hasOrgSpecific = all.Any(q => q.Code != null && q.Code.StartsWith("org_", StringComparison.OrdinalIgnoreCase));
            var filtered = hasOrgSpecific
                ? all.Where(q => isOrg
                    ? (q.Code != null && q.Code.StartsWith("org_", StringComparison.OrdinalIgnoreCase))
                    : (q.Code == null || !q.Code.StartsWith("org_", StringComparison.OrdinalIgnoreCase)))
                : all;

            return filtered
                .Select(q => new SecurityQuestionOption { Id = q.Id, Text = q.QuestionText })
                .ToList();
        }

        private IList<SecurityQuestionOption> GetAllCatalogUnused()
        {
            return _security.GetQuestions()
                .Where(q => q.IsActive)
                .OrderBy(q => q.SortOrder)
                .ThenBy(q => q.QuestionText)
                .Select(q => new SecurityQuestionOption { Id = q.Id, Text = q.QuestionText })
                .ToList();
        }

        public IList<AccountSecurityQuestionViewModel> GetAccountQuestions(string accountType, int accountId)
        {
            return AccountAnswers(accountType, accountId)
                .OrderBy(a => a.Position)
                .ThenBy(a => a.Id)
                .Select(a => new AccountSecurityQuestionViewModel
                {
                    QuestionId = a.QuestionId,
                    QuestionText = a.Question != null ? a.Question.QuestionText : null,
                    Position = a.Position,
                    IsTemporary = a.IsTemporary
                })
                .ToList();
        }

        public SecurityQuestionsFormViewModel GetForm(string accountType, int accountId)
        {
            var questions = GetAccountQuestions(accountType, accountId);
            var model = new SecurityQuestionsFormViewModel
            {
                AccountType = NormalizeAccountType(accountType),
                AccountId = accountId,
                Options = GetCatalog(accountType),
                HasExistingAnswers = questions.Count > 0,
                HasTemporaryAnswers = questions.Any(q => q.IsTemporary)
            };

            foreach (var question in questions.Take(MaximumQuestions))
            {
                model.Questions.Add(question);
            }

            // Always give the form room for the three required rows.
            for (var i = model.Questions.Count; i < MinimumQuestions; i++)
            {
                model.Questions.Add(new AccountSecurityQuestionViewModel { Position = i + 1 });
            }

            return model;
        }

        public ServiceResult ValidateAnswers(IList<SecurityAnswerInput> answers)
        {
            var result = new ServiceResult();
            var entries = (answers ?? new List<SecurityAnswerInput>())
                .Where(a => a != null && (a.QuestionId > 0 || !string.IsNullOrWhiteSpace(a.Answer)))
                .ToList();

            if (entries.Count < MinimumQuestions)
            {
                result.Errors["Answers"] = $"Choose at least {MinimumQuestions} questions and answers.";
                return result;
            }
            if (entries.Count > MaximumQuestions)
            {
                result.Errors["Answers"] = $"You can set up to {MaximumQuestions} questions.";
                return result;
            }

            var catalog = _security.GetQuestions().Where(q => q.IsActive).ToList();
            var used = new HashSet<int>();

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.QuestionId <= 0)
                {
                    result.Errors[$"Answers[{i}].QuestionId"] = "Choose a question.";
                    continue;
                }

                var question = catalog.FirstOrDefault(q => q.Id == entry.QuestionId);
                if (question == null)
                {
                    result.Errors[$"Answers[{i}].QuestionId"] = "That question is no longer available.";
                    continue;
                }
                if (!used.Add(entry.QuestionId))
                {
                    result.Errors[$"Answers[{i}].QuestionId"] = "Choose a different question.";
                }

                var answer = NormalizeAnswer(entry.Answer);
                if (answer.Length == 0)
                {
                    result.Errors[$"Answers[{i}].Answer"] = "Enter your answer.";
                }
                else if (answer.Length < MinimumAnswerLength)
                {
                    result.Errors[$"Answers[{i}].Answer"] = "The answer is too short.";
                }
                else if (answer.Length > MaximumAnswerLength)
                {
                    result.Errors[$"Answers[{i}].Answer"] = $"The answer must be {MaximumAnswerLength} characters or fewer.";
                }
                else if (string.Equals(answer, NormalizeAnswer(question.QuestionText), StringComparison.Ordinal))
                {
                    result.Errors[$"Answers[{i}].Answer"] = "The answer must be different from the question.";
                }
            }

            result.Success = result.Errors.Count == 0;
            if (!result.Success)
            {
                result.Message = "Please fix the highlighted recovery questions.";
            }
            return result;
        }

        public ServiceResult SaveQuestions(string accountType, int accountId, IList<SecurityAnswerInput> answers, string currentPassword)
        {
            var validation = ValidateAnswers(answers);
            if (!validation.Success)
            {
                return validation;
            }

            var type = NormalizeAccountType(accountType);
            var existing = AccountAnswers(type, accountId).ToList();

            if (existing.Count > 0)
            {
                var hash = GetPasswordHash(type, accountId);
                if (hash == null)
                {
                    return ServiceResult.Fail("We could not find your account.");
                }
                if (PasswordManager.EncryptPassword(currentPassword ?? string.Empty) != hash)
                {
                    var wrong = new ServiceResult();
                    wrong.Errors["CurrentPassword"] = "Your current password is incorrect.";
                    wrong.Message = "Your recovery questions were not changed.";
                    return wrong;
                }
            }

            var replacements = BuildAnswers(type, accountId, answers).ToList();
            if (existing.Count > 0)
            {
                _security.RemoveAnswers(existing);
            }
            _security.AddAnswers(replacements);

            if (type == RecoveryAccountTypes.Organization)
            {
                var org = _users.GetOrganizations().FirstOrDefault(o => o.Id == accountId);
                _audit?.Record("Security", "Recovery questions updated", accountId,
                    $"Organization {org?.Name ?? accountId.ToString()} updated its account recovery questions.",
                    null, org?.OrganizationId);
            }
            else
            {
                _audit?.Record("Security", "Recovery questions updated", accountId,
                    $"Student #{accountId} updated their account recovery questions.", accountId);
            }

            return ServiceResult.Ok("Your account recovery questions were updated.");
        }

        public ServiceResult SaveRegistrationAnswers(string accountType, int accountId, IList<SecurityAnswerInput> answers)
        {
            var validation = ValidateAnswers(answers);
            if (!validation.Success)
            {
                return validation;
            }

            var type = NormalizeAccountType(accountType);
            var created = BuildAnswers(type, accountId, answers).ToList();
            _security.AddAnswers(created);

            if (type == RecoveryAccountTypes.Organization)
            {
                var org = _users.GetOrganizations().FirstOrDefault(o => o.Id == accountId);
                _audit?.Record("Security", "Recovery questions set", accountId,
                    $"Organization {org?.Name ?? accountId.ToString()} set its account recovery questions.",
                    null, org?.OrganizationId);
            }
            else
            {
                _audit?.Record("Security", "Recovery questions set", accountId,
                    $"Student #{accountId} set their account recovery questions.", accountId);
            }
            return ServiceResult.Ok("Your account recovery questions were saved.");
        }

        public bool HasQuestions(string accountType, int accountId)
        {
            return AccountAnswers(accountType, accountId).Any();
        }

        public bool HasTemporaryAnswers(string accountType, int accountId)
        {
            return AccountAnswers(accountType, accountId).Any(a => a.IsTemporary);
        }

        public IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId)
        {
            var stored = AccountAnswers(accountType, accountId)
                .OrderBy(a => a.Position)
                .ThenBy(a => a.Id)
                .ToList();

            if (stored.Count < MinimumQuestions)
            {
                return new List<AccountSecurityQuestionViewModel>();
            }

            var selected = stored
                .OrderBy(_ => Random.Shared.Next())
                .Take(MinimumQuestions)
                .OrderBy(a => a.Position)
                .Select(ToChallenge)
                .ToList();

            return selected;
        }

        public IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId, IList<int> questionIds)
        {
            var ids = questionIds ?? new List<int>();
            if (ids.Count == 0)
            {
                return new List<AccountSecurityQuestionViewModel>();
            }

            var stored = AccountAnswers(accountType, accountId).ToList();
            var result = new List<AccountSecurityQuestionViewModel>();
            foreach (var id in ids)
            {
                var answer = stored.FirstOrDefault(a => a.QuestionId == id);
                if (answer != null)
                {
                    result.Add(ToChallenge(answer));
                }
            }
            return result;
        }

        public bool VerifyAnswers(string accountType, int accountId, IList<SecurityAnswerInput> answers)
        {
            var submitted = (answers ?? new List<SecurityAnswerInput>())
                .Where(a => a != null && a.QuestionId > 0 && !string.IsNullOrWhiteSpace(a.Answer))
                .ToList();

            if (submitted.Count < MinimumQuestions)
            {
                return false;
            }

            var stored = AccountAnswers(accountType, accountId).ToList();
            var correct = 0;

            foreach (var entry in submitted)
            {
                var saved = stored.FirstOrDefault(a => a.QuestionId == entry.QuestionId);
                if (saved == null || string.IsNullOrWhiteSpace(saved.AnswerHash))
                {
                    return false;
                }

                bool matches;
                try
                {
                    matches = BCrypt.Net.BCrypt.Verify(NormalizeAnswer(entry.Answer), saved.AnswerHash);
                }
                catch (Exception)
                {
                    matches = false;
                }

                if (!matches)
                {
                    return false;
                }
                correct++;
            }

            return correct >= MinimumQuestions;
        }

        public string NormalizeAnswer(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer))
            {
                return string.Empty;
            }
            return Whitespace.Replace(answer.Trim(), " ").ToLowerInvariant();
        }

        // ------------------------------------------------------------------ helpers

        private IQueryable<AccountSecurityAnswer> AccountAnswers(string accountType, int accountId)
        {
            if (string.Equals(accountType, RecoveryAccountTypes.Organization, StringComparison.OrdinalIgnoreCase))
            {
                return _security.GetAnswers()
                    .Where(a => a.AccountType == RecoveryAccountTypes.Organization && a.OrganizationId == accountId);
            }

            return _security.GetAnswers()
                .Where(a => a.AccountType == RecoveryAccountTypes.User && a.UserId == accountId);
        }

        private static AccountSecurityQuestionViewModel ToChallenge(AccountSecurityAnswer answer)
        {
            return new AccountSecurityQuestionViewModel
            {
                QuestionId = answer.QuestionId,
                QuestionText = answer.Question != null ? answer.Question.QuestionText : null,
                Position = answer.Position,
                IsTemporary = answer.IsTemporary
            };
        }

        private IEnumerable<AccountSecurityAnswer> BuildAnswers(string accountType, int accountId, IList<SecurityAnswerInput> answers)
        {
            var now = DateTime.Now;
            var list = new List<AccountSecurityAnswer>();
            var position = 1;
            foreach (var entry in answers.Where(a => a != null && a.QuestionId > 0 && !string.IsNullOrWhiteSpace(a.Answer)))
            {
                list.Add(new AccountSecurityAnswer
                {
                    AccountType = accountType,
                    UserId = accountType == RecoveryAccountTypes.User ? accountId : (int?)null,
                    OrganizationId = accountType == RecoveryAccountTypes.Organization ? accountId : (int?)null,
                    QuestionId = entry.QuestionId,
                    AnswerHash = BCrypt.Net.BCrypt.HashPassword(NormalizeAnswer(entry.Answer)),
                    Position = position++,
                    IsTemporary = false,
                    CreatedTime = now,
                    UpdatedTime = now
                });
            }
            return list;
        }

        private string GetPasswordHash(string accountType, int accountId)
        {
            if (accountType == RecoveryAccountTypes.Organization)
            {
                return _users.GetOrganizations().FirstOrDefault(o => o.Id == accountId)?.PasswordHash;
            }
            return _users.GetUsers().FirstOrDefault(u => u.Id == accountId)?.PasswordHash;
        }

        private static string NormalizeAccountType(string accountType)
        {
            return string.Equals(accountType, RecoveryAccountTypes.Organization, StringComparison.OrdinalIgnoreCase)
                ? RecoveryAccountTypes.Organization
                : RecoveryAccountTypes.User;
        }
    }
}
