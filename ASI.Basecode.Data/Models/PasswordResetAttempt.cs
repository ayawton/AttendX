using System;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// Failed-answer counter used to throttle forgotten-password attempts per account.
/// </summary>
public partial class PasswordResetAttempt
{
    public int Id { get; set; }

    /// <summary>User or Organization.</summary>
    public string AccountType { get; set; }

    public int? UserId { get; set; }

    public int? OrganizationId { get; set; }

    public int FailedCount { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime UpdatedTime { get; set; }
}
