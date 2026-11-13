using System;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// A hashed answer to one curated security question for either a dbo.users account
/// or a dbo.organizations account. Exactly one of UserId / OrganizationId is set.
/// </summary>
public partial class AccountSecurityAnswer
{
    public int Id { get; set; }

    /// <summary>User or Organization.</summary>
    public string AccountType { get; set; }

    public int? UserId { get; set; }

    public int? OrganizationId { get; set; }

    public int QuestionId { get; set; }

    /// <summary>BCrypt hash of the normalized answer. The answer itself is never stored.</summary>
    public string AnswerHash { get; set; }

    public int Position { get; set; }

    /// <summary>True for answers seeded by the legacy-account backfill ("TEST").</summary>
    public bool IsTemporary { get; set; }

    public DateTime CreatedTime { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual SecurityQuestion Question { get; set; }

    public virtual User User { get; set; }

    public virtual Organization Organization { get; set; }
}
