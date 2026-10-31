using System;
using System.Collections.Generic;

namespace ASI.Basecode.Data.Models;

public partial class Event
{
    public int Id { get; set; }

    public int OrganizationId { get; set; }

    public string Title { get; set; }

    public string Description { get; set; }

    public string Category { get; set; }

    public string PosterUrl { get; set; }

    public string Venue { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public DateTime RegistrationDeadline { get; set; }

    public int Capacity { get; set; }

    public bool AllowWaitlist { get; set; }

    public string EventQrCode { get; set; }

    public string Status { get; set; }

    public string CancellationReason { get; set; }

    public int? CreatedBy { get; set; }

    public DateTime CreatedTime { get; set; }

    public DateTime UpdatedTime { get; set; }

    public int? UpdatedBy { get; set; }

    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    public virtual User CreatedByNavigation { get; set; }

    public virtual ICollection<EventRegistration> EventRegistrations { get; set; } = new List<EventRegistration>();

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    public virtual Organization Organization { get; set; }

    public virtual User UpdatedByNavigation { get; set; }
}
