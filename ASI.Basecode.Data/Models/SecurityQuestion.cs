using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// A curated account-recovery question. Users pick three to five of these and store a hashed answer.
/// </summary>
public partial class SecurityQuestion
{
    public int Id { get; set; }

    /// <summary>Stable key used by setup scripts and the legacy-account backfill.</summary>
    public string Code { get; set; }

    public string QuestionText { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    public DateTime CreatedTime { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual ICollection<AccountSecurityAnswer> Answers { get; set; } = new List<AccountSecurityAnswer>();
}
