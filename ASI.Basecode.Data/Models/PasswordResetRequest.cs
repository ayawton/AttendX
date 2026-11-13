using System;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// A password reset request. Students with verified answers are completed immediately;
/// organizations and fallback requests wait for an administrator decision.
/// </summary>
public partial class PasswordResetRequest
{
    public int Id { get; set; }

    /// <summary>User or Organization.</summary>
    public string AccountType { get; set; }

    public int? UserId { get; set; }

    public int? OrganizationId { get; set; }

    /// <summary>The proposed password, encrypted with the same PasswordManager used for login passwords.</summary>
    public string ProposedPassword { get; set; }

    /// <summary>True when the requester answered the security questions correctly.</summary>
    public bool QuestionsVerified { get; set; }

    /// <summary>Short code the requester keeps to check the request status.</summary>
    public string ReferenceCode { get; set; }

    /// <summary>Pending, Approved, Rejected, Completed, Expired, Cancelled or Superseded.</summary>
    public string Status { get; set; }

    public string RequestNote { get; set; }

    public DateTime RequestedTime { get; set; }

    public DateTime ExpiresTime { get; set; }

    public int? ReviewedBy { get; set; }

    public DateTime? ReviewedTime { get; set; }

    public string ReviewNote { get; set; }

    public DateTime CreatedTime { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual User User { get; set; }

    public virtual Organization Organization { get; set; }

    public virtual User ReviewedByNavigation { get; set; }
}
