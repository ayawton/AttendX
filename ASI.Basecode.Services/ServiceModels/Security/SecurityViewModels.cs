using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ASI.Basecode.Services.ServiceModels.Security
{
    /// <summary>The two kinds of accounts that can recover a forgotten password.</summary>
    public static class RecoveryAccountTypes
    {
        public const string User = "User";
        public const string Organization = "Organization";

        public static string Label(string accountType) =>
            string.Equals(accountType, Organization, StringComparison.OrdinalIgnoreCase)
                ? "Organization"
                : "Student";
    }

    public static class RecoveryStatuses
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Completed = "Completed";
        public const string Expired = "Expired";
        public const string Cancelled = "Cancelled";
        public const string Superseded = "Superseded";
    }

    public class SecurityQuestionOption
    {
        public int Id { get; set; }
        public string Text { get; set; }
    }

    public class SecurityAnswerInput
    {
        public int QuestionId { get; set; }
        public string Answer { get; set; }
    }

    /// <summary>Posted by the "Account recovery" forms on the student profile and organization page.</summary>
    public class SecurityQuestionSetupModel
    {
        public List<SecurityAnswerInput> Answers { get; set; } = new List<SecurityAnswerInput>();

        /// <summary>Required only when the account already has recovery questions.</summary>
        public string CurrentPassword { get; set; }
    }

    public class AccountSecurityQuestionViewModel
    {
        public int QuestionId { get; set; }
        public string QuestionText { get; set; }

        /// <summary>Form input. Never populated from stored data.</summary>
        public string Answer { get; set; }

        public int Position { get; set; }
        public bool IsTemporary { get; set; }
    }

    /// <summary>Everything the profile/organization page needs to render the recovery-question form.</summary>
    public class SecurityQuestionsFormViewModel
    {
        public string AccountType { get; set; }
        public int AccountId { get; set; }
        public IList<AccountSecurityQuestionViewModel> Questions { get; set; } = new List<AccountSecurityQuestionViewModel>();
        public IList<SecurityQuestionOption> Options { get; set; } = new List<SecurityQuestionOption>();
        public bool HasExistingAnswers { get; set; }
        public bool HasTemporaryAnswers { get; set; }
    }

    // ------------------------------------------------------------ forgot password

    public class ResetIdentifyModel
    {
        [Required(ErrorMessage = "Enter your student ID or organization ID.")]
        public string LoginId { get; set; }

        [Required(ErrorMessage = "Enter the email address on the account.")]
        public string Email { get; set; }

        /// <summary>Set after a matched ID/email when the account cannot use questions.</summary>
        public bool FallbackAvailable { get; set; }

        public string FallbackLoginId { get; set; }
        public string FallbackEmail { get; set; }
        public string Message { get; set; }
    }

    public class ResetChallengeModel
    {
        public string AccountType { get; set; }
        public int AccountId { get; set; }
        public string DisplayName { get; set; }
        public string LoginId { get; set; }
        public IList<AccountSecurityQuestionViewModel> Questions { get; set; } = new List<AccountSecurityQuestionViewModel>();
        public List<SecurityAnswerInput> Answers { get; set; } = new List<SecurityAnswerInput>();

        [Required(ErrorMessage = "Enter a new password.")]
        public string NewPassword { get; set; }

        [Required(ErrorMessage = "Confirm the new password.")]
        public string ConfirmPassword { get; set; }
    }

    public class ResetFallbackModel
    {
        [Required(ErrorMessage = "Enter your student ID or organization ID.")]
        public string LoginId { get; set; }

        [Required(ErrorMessage = "Enter the email address on the account.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Enter a new password.")]
        public string NewPassword { get; set; }

        [Required(ErrorMessage = "Confirm the new password.")]
        public string ConfirmPassword { get; set; }

        [StringLength(500, ErrorMessage = "The note must be 500 characters or fewer.")]
        public string Note { get; set; }
    }

    public class ResetStatusLookupModel
    {
        [Required(ErrorMessage = "Enter the request reference.")]
        public string ReferenceCode { get; set; }

        [Required(ErrorMessage = "Enter your student ID or organization ID.")]
        public string LoginId { get; set; }
    }

    public class ResetIdentityResult
    {
        public bool Found { get; set; }
        public string AccountType { get; set; }
        public int AccountId { get; set; }
        public string DisplayName { get; set; }
        public string LoginId { get; set; }
        public string Email { get; set; }
        public string Status { get; set; }
        public bool HasQuestions { get; set; }
        public bool UsesTemporaryAnswers { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTime? LockedUntil { get; set; }
        public bool CanUseQuestions { get; set; }
        public string Message { get; set; }
    }

    public class ResetSubmissionResult
    {
        public bool Success { get; set; }
        public bool RequiresApproval { get; set; }
        public bool LockedOut { get; set; }
        public string ReferenceCode { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
    }

    public class ResetStatusResult
    {
        public bool Found { get; set; }
        public string AccountType { get; set; }
        public string ReferenceCode { get; set; }
        public string Status { get; set; }
        public DateTime RequestedTime { get; set; }
        public DateTime ExpiresTime { get; set; }
        public DateTime? ReviewedTime { get; set; }
        public string ReviewNote { get; set; }
        public string Message { get; set; }
    }

    // ------------------------------------------------------------ admin queue

    public class AdminResetRequestRowViewModel
    {
        public int Id { get; set; }
        public string ReferenceCode { get; set; }
        public string AccountType { get; set; }
        public string AccountTypeLabel { get; set; }
        public string RequesterName { get; set; }
        public string LoginId { get; set; }
        public string Email { get; set; }
        public string OrganizationName { get; set; }
        public DateTime RequestedTime { get; set; }
        public DateTime ExpiresTime { get; set; }
        public string Status { get; set; }
        public bool QuestionsVerified { get; set; }
        public string RequestNote { get; set; }
        public string ReviewedByName { get; set; }
        public DateTime? ReviewedTime { get; set; }
        public string ReviewNote { get; set; }
        public bool IsPending => string.Equals(Status, RecoveryStatuses.Pending, StringComparison.OrdinalIgnoreCase);
    }

    public class AdminResetRequestsPageViewModel
    {
        public IList<AdminResetRequestRowViewModel> Requests { get; set; } = new List<AdminResetRequestRowViewModel>();
        public string Query { get; set; }
        public string StatusFilter { get; set; }
        public int PendingCount { get; set; }
        public int ApprovedCount { get; set; }
        public int RejectedCount { get; set; }
    }
}
