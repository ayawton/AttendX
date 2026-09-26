using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int? EventId { get; set; }

    public string Title { get; set; }

    public string Message { get; set; }

    public string Type { get; set; }

    public bool IsRead { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual Event Event { get; set; }

    public virtual User UpdatedByNavigation { get; set; }

    public virtual User User { get; set; }
}
