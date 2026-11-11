using ASI.Basecode.Data.Models;
using System;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// The definitions every report shares, so all seven reports count the same way.
    /// Agreed with the group:
    ///  - A confirmed registrant with no attendance record becomes Absent automatically once the event has ended.
    ///  - Expected attendees = confirmed registrations minus Excused.
    ///  - Attendance % = (Present + Late) / expected attendees.
    /// </summary>
    public static class ReportRules
    {
        public const string Present = "Present";
        public const string Late = "Late";
        public const string Absent = "Absent";
        public const string Excused = "Excused";
        public const string NotCheckedIn = "Not checked in";
        public const string Waitlisted = "Waitlisted";
        public const string RegistrationCancelled = "Registration cancelled";
        public const string EventCancelled = "Event cancelled";

        /// <summary>Organization member roles that may view their organization's reports (highest first).</summary>
        public static readonly string[] StaffRoles = { "Admin", "Officer", "Staff" };

        /// <summary>
        /// The attendance result of one registration.
        /// Pass the clock-aware status from EventRules.EffectiveStatus, not the stored one,
        /// so an event whose end time has passed counts as Completed even if nobody changed its status.
        /// </summary>
        public static string AttendanceOutcome(EventRegistration registration, string effectiveEventStatus)
        {
            if (registration.Status == RegistrationStatuses.Cancelled)
            {
                return RegistrationCancelled;
            }
            if (registration.Status == RegistrationStatuses.Waitlisted)
            {
                return Waitlisted;
            }
            if (registration.Attendance != null)
            {
                // Present, Late, Absent or Excused, as recorded by check-in or by staff.
                return registration.Attendance.Status;
            }
            if (effectiveEventStatus == EventStatuses.Cancelled)
            {
                return EventCancelled;
            }
            return effectiveEventStatus == EventStatuses.Completed ? Absent : NotCheckedIn;
        }

        /// <summary>Confirmed registrations minus those marked Excused.</summary>
        public static int ExpectedAttendees(int confirmed, int excused)
        {
            return Math.Max(0, confirmed - excused);
        }

        /// <summary>(Present + Late) / expected attendees, as a percentage with one decimal.</summary>
        public static double AttendanceRate(int present, int late, int expected)
        {
            return Percent(present + late, expected);
        }

        public static double Percent(int part, int whole)
        {
            return whole > 0 ? Math.Round(part * 100.0 / whole, 1) : 0;
        }
    }
}
