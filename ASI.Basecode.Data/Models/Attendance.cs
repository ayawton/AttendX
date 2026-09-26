using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class Attendance
{
    public int Id { get; set; }

    public int RegistrationId { get; set; }

    public int EventId { get; set; }

    public int StudentId { get; set; }

    public DateTime CheckInTime { get; set; }

    public string AttendanceMethod { get; set; }

    public string Status { get; set; }

    public string Notes { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public DateTime UpdatedTime { get; set; }

    public virtual ICollection<AttendanceModificationLog> AttendanceModificationLogs { get; set; } = new List<AttendanceModificationLog>();

    public virtual User CreatedByNavigation { get; set; }

    public virtual Event Event { get; set; }

    public virtual EventRegistration Registration { get; set; }

    public virtual User Student { get; set; }

    public virtual User UpdatedByNavigation { get; set; }
}
