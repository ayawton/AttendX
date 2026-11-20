using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>Curated security questions and the hashed answers stored for an account.</summary>
    public interface ISecurityQuestionService
    {
        IList<SecurityQuestionOption> GetCatalog(string accountType = null);

        /// <summary>Current question choices for an account, without answers.</summary>
        IList<AccountSecurityQuestionViewModel> GetAccountQuestions(string accountType, int accountId);

        SecurityQuestionsFormViewModel GetForm(string accountType, int accountId);

        /// <summary>Checks the 3-5 submitted questions and answers before anything is saved.</summary>
        ServiceResult ValidateAnswers(IList<SecurityAnswerInput> answers);

        /// <summary>Replaces the account's recovery questions. Requires the current password when answers already exist.</summary>
        ServiceResult SaveQuestions(string accountType, int accountId, IList<SecurityAnswerInput> answers, string currentPassword);

        /// <summary>Saves registration answers for a newly created account (no current password needed).</summary>
        ServiceResult SaveRegistrationAnswers(string accountType, int accountId, IList<SecurityAnswerInput> answers);

        bool HasQuestions(string accountType, int accountId);

        bool HasTemporaryAnswers(string accountType, int accountId);

        /// <summary>Three randomly selected questions, or fewer when the account has fewer.</summary>
        IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId);

        IList<AccountSecurityQuestionViewModel> GetChallenge(string accountType, int accountId, IList<int> questionIds);

        /// <summary>Verifies the answers for the requested question IDs. Does not throttle; the reset service does.</summary>
        bool VerifyAnswers(string accountType, int accountId, IList<SecurityAnswerInput> answers);

        string NormalizeAnswer(string answer);
    }
}
