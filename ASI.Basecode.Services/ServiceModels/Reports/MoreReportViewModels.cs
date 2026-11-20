using System;
using System.Collections.Generic;

namespace ASI.Basecode.Services.ServiceModels.Reports
{
    // =====================================================================
    // Attendance Percentage
    // =====================================================================

    /// <summary>Attendance Percentage page: one tab per event, one tab per student.</summary>
    public class PercentageReportViewModel
    {
        /// <summary>"events" or "students".</summary>
        public string View { get; set; } = "events";
        public string Search { get; set; } = string.Empty;

        /// <summary>"default", "lowest" or "highest".</summary>
        public string Sort { get; set; } = "default";

        public string ScopeName { get; set; }
        public DateTime GeneratedAt { get; set; }

        // ---- Overall numbers, from completed events only
        public int CompletedEventCount { get; set; }
        public int TotalExpected { get; set; }
        public int TotalAttended { get; set; }
        public double OverallRate { get; set; }

        public IList<EventRateRow> EventRows { get; set; } = new List<EventRateRow>();
        public IList<StudentRateRow> StudentRows { get; set; } = new List<StudentRateRow>();
    }

    public class EventRateRow
    {
        public int RowNumber { get; set; }
        public int EventId { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public DateTime Start { get; set; }
        public string DateText { get; set; }
        public string Status { get; set; }
        public int Confirmed { get; set; }
        public int Present { get; set; }
        public int Late { get; set; }
        public int Excused { get; set; }
        public int Absent { get; set; }
        public int NotCheckedIn { get; set; }
        public int Expected { get; set; }
        public double Rate { get; set; }

        /// <summary>False for upcoming or cancelled events, where a rate means nothing yet.</summary>
        public bool HasRate { get; set; }

        /// <summary>True once the event has ended.</summary>
        public bool IsFinal { get; set; }
    }

    public class StudentRateRow
    {
        public int RowNumber { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string LastName { get; set; }
        public string FirstName { get; set; }
        public string Program { get; set; }
        public string Organization { get; set; }
        public string Email { get; set; }

        /// <summary>Completed events the student was confirmed for.</summary>
        public int Events { get; set; }

        /// <summary>Present + Late.</summary>
        public int Attended { get; set; }
        public int Late { get; set; }
        public int Excused { get; set; }
        public int Absent { get; set; }
        public double Rate { get; set; }
    }

    // =====================================================================
    // Event Summary
    // =====================================================================

    public class EventSummaryViewModel
    {
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }
        public ReportEventHeader Event { get; set; }
        public string Message { get; set; }
        public string Notice { get; set; }
        public bool IsFinal { get; set; }
        public DateTime GeneratedAt { get; set; }

        // ---- Details
        public string Description { get; set; }
        public string CancellationReason { get; set; }
        public string RegistrationDeadlineText { get; set; }
        public bool AllowWaitlist { get; set; }

        // ---- Registration
        public int Capacity { get; set; }
        public int Confirmed { get; set; }
        public int Waitlisted { get; set; }
        public int Cancelled { get; set; }
        public int TotalRegistrations { get; set; }
        public double CapacityUsedPercent { get; set; }

        // ---- Attendance
        public int Present { get; set; }
        public int Late { get; set; }
        public int Excused { get; set; }
        public int Absent { get; set; }
        public int NotCheckedIn { get; set; }
        public int Expected { get; set; }
        public double AttendanceRate { get; set; }

        /// <summary>Present / (Present + Late).</summary>
        public double OnTimePercent { get; set; }

        // ---- Check-ins
        public int EventQrCheckIns { get; set; }
        public int PassQrCheckIns { get; set; }
        public int ManualCheckIns { get; set; }
        public string FirstCheckInText { get; set; }
        public string LastCheckInText { get; set; }
    }

    // =====================================================================
    // Printable Attendance Sheet
    // =====================================================================

    public class AttendanceSheetViewModel
    {
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }
        public ReportEventHeader Event { get; set; }
        public string Message { get; set; }
        public DateTime GeneratedAt { get; set; }

        /// <summary>"signin" = blank sheet to sign at the venue; "record" = printout of who attended.</summary>
        public string Mode { get; set; } = "signin";

        /// <summary>Empty numbered lines at the end of the sign-in sheet for walk-ins.</summary>
        public int BlankRows { get; set; }

        public IList<AttendanceReportRow> Rows { get; set; } = new List<AttendanceReportRow>();

        public int Present { get; set; }
        public int Late { get; set; }
        public int Excused { get; set; }
        public int Absent { get; set; }
        public int NotCheckedIn { get; set; }
    }

    // =====================================================================
    // Export Records
    // =====================================================================

    public class ReportExportViewModel
    {
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }
        public ReportEventHeader Event { get; set; }
        public string Message { get; set; }
        public string ScopeName { get; set; }
    }

    /// <summary>A CSV file ready to download.</summary>
    public class ReportCsvFile
    {
        public byte[] Content { get; set; }
        public string FileName { get; set; }
    }
}
