using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class Role
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual User UpdatedByNavigation { get; set; }

    public virtual ICollection<User> Users { get; set; } = new List<User>();
}
