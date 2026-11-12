using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class AttendanceModificationLog
{
    public int Id { get; set; }

    public int AttendanceId { get; set; }

    public string PreviousStatus { get; set; }

    public string NewStatus { get; set; }

    public string Reason { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual Attendance Attendance { get; set; }

    public virtual User CreatedByNavigation { get; set; }

    public virtual User UpdatedByNavigation { get; set; }
}
