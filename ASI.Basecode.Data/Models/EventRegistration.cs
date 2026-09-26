using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class EventRegistration
{
    public int Id { get; set; }

    public int EventId { get; set; }

    public int StudentId { get; set; }

    public string IndividualQrCode { get; set; }

    public string Status { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string CancellationReason { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual Attendance Attendance { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual Event Event { get; set; }

    public virtual User Student { get; set; }

    public virtual User UpdatedByNavigation { get; set; }
}
