using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using System;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>Forgotten-password flow: identify, answer questions, submit, approve and check status.</summary>
    public interface IPasswordResetService
    {
        ResetIdentityResult Identify(string loginId, string email);

        IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId);

        IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId, IList<int> questionIds);

        /// <summary>
        /// Verifies the answers and either applies the new password immediately (students with real answers)
        /// or creates a pending request (organizations, and students still using temporary answers).
        /// </summary>
        ResetSubmissionResult SubmitReset(string accountType, int accountId, IList<SecurityAnswerInput> answers,
            string newPassword, string confirmPassword, string note);

        /// <summary>Creates a pending request when the account has no questions, failed them, or is locked out.</summary>
        ResetSubmissionResult SubmitFallbackRequest(string loginId, string email, string newPassword,
            string confirmPassword, string note);

        ResetStatusResult GetStatus(string referenceCode, string loginId);

        // ------------------------------------------------------------ admin queue

        AdminResetRequestsPageViewModel GetRequestsPage(string query, string status);

        int GetPendingCount();

        ServiceResult Approve(int requestId, int adminId);

        ServiceResult Reject(int requestId, string reason, int adminId);

        /// <summary>Marks any pending request as superseded after an administrator resets the password manually.</summary>
        void SupersedePendingFor(string accountType, int accountId);
    }
}
