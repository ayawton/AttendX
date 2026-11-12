using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class ActivityLog
{
    public int Id { get; set; }

    public string Module { get; set; }

    public string Action { get; set; }

    public int RecordId { get; set; }

    public string Details { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual User UpdatedByNavigation { get; set; }
}
