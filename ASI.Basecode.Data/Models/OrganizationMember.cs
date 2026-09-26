using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class OrganizationMember
{
    public int Id { get; set; }

    public int OrganizationId { get; set; }

    public int UserId { get; set; }

    public string MemberRole { get; set; }

    public string Status { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual Organization Organization { get; set; }

    public virtual User UpdatedByNavigation { get; set; }

    public virtual User User { get; set; }
}
