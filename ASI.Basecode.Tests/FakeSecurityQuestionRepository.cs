using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;

namespace ASI.Basecode.Tests
{
    /// <summary>In-memory store for security questions, answers, reset requests and lockout counters.</summary>
    public class FakeSecurityQuestionRepository : ISecurityQuestionRepository
    {
        public List<SecurityQuestion> Questions { get; } = new List<SecurityQuestion>();
        public List<AccountSecurityAnswer> Answers { get; } = new List<AccountSecurityAnswer>();
        public List<PasswordResetRequest> ResetRequests { get; } = new List<PasswordResetRequest>();
        public List<PasswordResetAttempt> Attempts { get; } = new List<PasswordResetAttempt>();

        public IQueryable<SecurityQuestion> GetQuestions() => Questions.AsQueryable();

        public IQueryable<AccountSecurityAnswer> GetAnswers()
        {
            foreach (var answer in Answers)
            {
                answer.Question ??= Questions.FirstOrDefault(q => q.Id == answer.QuestionId);
            }
            return Answers.AsQueryable();
        }

        public IQueryable<PasswordResetRequest> GetResetRequests() => ResetRequests.AsQueryable();

        public IQueryable<PasswordResetAttempt> GetAttempts() => Attempts.AsQueryable();

        public void AddAnswer(AccountSecurityAnswer answer)
        {
            Attach(answer);
            Answers.Add(answer);
        }

        public void AddAnswers(IEnumerable<AccountSecurityAnswer> answers)
        {
            foreach (var answer in answers ?? Enumerable.Empty<AccountSecurityAnswer>())
            {
                Attach(answer);
                Answers.Add(answer);
            }
        }

        public void UpdateAnswer(AccountSecurityAnswer answer)
        {
            if (!Answers.Contains(answer))
            {
                Attach(answer);
                Answers.Add(answer);
            }
        }

        public void RemoveAnswers(IEnumerable<AccountSecurityAnswer> answers)
        {
            foreach (var answer in (answers ?? Enumerable.Empty<AccountSecurityAnswer>()).ToList())
            {
                Answers.Remove(answer);
            }
        }

        public void AddResetRequest(PasswordResetRequest request)
        {
            if (request.Id == 0)
            {
                request.Id = ResetRequests.Count == 0 ? 1 : ResetRequests.Max(r => r.Id) + 1;
            }
            ResetRequests.Add(request);
        }

        public void UpdateResetRequest(PasswordResetRequest request)
        {
            if (!ResetRequests.Contains(request))
            {
                ResetRequests.Add(request);
            }
        }

        public void AddAttempt(PasswordResetAttempt attempt)
        {
            if (attempt.Id == 0)
            {
                attempt.Id = Attempts.Count == 0 ? 1 : Attempts.Max(a => a.Id) + 1;
            }
            Attempts.Add(attempt);
        }

        public void UpdateAttempt(PasswordResetAttempt attempt)
        {
            if (!Attempts.Contains(attempt))
            {
                Attempts.Add(attempt);
            }
        }

        public void Save()
        {
        }

        private void Attach(AccountSecurityAnswer answer)
        {
            if (answer.Question == null)
            {
                answer.Question = Questions.FirstOrDefault(q => q.Id == answer.QuestionId);
            }
        }
    }
}
