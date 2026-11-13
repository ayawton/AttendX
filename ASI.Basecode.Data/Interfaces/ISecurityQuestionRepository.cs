using ASI.Basecode.Data.Models;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    /// <summary>Data access for account-recovery questions, security answers, and password reset requests.</summary>
    public interface ISecurityQuestionRepository
    {
        IQueryable<SecurityQuestion> GetQuestions();
        IQueryable<AccountSecurityAnswer> GetAnswers();
        IQueryable<PasswordResetRequest> GetResetRequests();
        IQueryable<PasswordResetAttempt> GetAttempts();

        void AddAnswer(AccountSecurityAnswer answer);
        void AddAnswers(IEnumerable<AccountSecurityAnswer> answers);
        void UpdateAnswer(AccountSecurityAnswer answer);
        void RemoveAnswers(IEnumerable<AccountSecurityAnswer> answers);

        void AddResetRequest(PasswordResetRequest request);
        void UpdateResetRequest(PasswordResetRequest request);

        void AddAttempt(PasswordResetAttempt attempt);
        void UpdateAttempt(PasswordResetAttempt attempt);

        void Save();
    }
}
