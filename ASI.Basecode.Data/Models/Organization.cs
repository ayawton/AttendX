using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class Organization
{
    public int Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public string LogoUrl { get; set; }

    public string Status { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public string OrganizationId { get; set; }

    public string Course { get; set; }

    public string ContactEmail { get; set; }

    public string PasswordHash { get; set; }

    public string AdminFirstName { get; set; }

    public string AdminLastName { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual ICollection<Event> Events { get; set; } = new List<Event>();

    public virtual ICollection<OrganizationMember> OrganizationMembers { get; set; } = new List<OrganizationMember>();

    public virtual User UpdatedByNavigation { get; set; }
}
