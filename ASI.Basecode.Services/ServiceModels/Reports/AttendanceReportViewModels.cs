using System;
using System.Collections.Generic;

namespace ASI.Basecode.Services.ServiceModels.Reports
{
    /// <summary>
    /// One confirmed registrant and how their attendance turned out.
    /// Used by both the Attendance Report and the Absent Participant Report.
    /// </summary>
    public class AttendanceReportRow
    {
        public int RowNumber { get; set; }
        public int RegistrationId { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Program { get; set; }

        /// <summary>Present, Late, Excused, Absent, Not checked in (or Event cancelled).</summary>
        public string Outcome { get; set; }

        /// <summary>True when there is no attendance record and the student counts as Absent because the event ended.</summary>
        public bool IsAutoAbsent { get; set; }

        public DateTime? CheckInTime { get; set; }
        public string CheckInTimeText { get; set; }

        /// <summary>"Event QR", "Pass QR", "Manual" or "—".</summary>
        public string Method { get; set; }

        public string Notes { get; set; }
    }

    /// <summary>Everything the Attendance Report page needs.</summary>
    public class AttendanceReportViewModel
    {
        // ---- Filters
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }

        /// <summary>All, Present, Late, Excused, Absent or Not checked in.</summary>
        public string OutcomeFilter { get; set; } = "All";
        public string Search { get; set; } = string.Empty;

        // ---- Event
        public ReportEventHeader Event { get; set; }
        public string Message { get; set; }

        /// <summary>Explains the numbers when the event has not ended yet or was cancelled.</summary>
        public string Notice { get; set; }

        /// <summary>True once the event has ended, so the numbers will not change any more.</summary>
        public bool IsFinal { get; set; }

        // ---- Totals for the whole event, ignoring the filters
        public int ConfirmedCount { get; set; }
        public int PresentCount { get; set; }
        public int LateCount { get; set; }
        public int ExcusedCount { get; set; }
        public int AbsentCount { get; set; }
        public int NotCheckedInCount { get; set; }

        /// <summary>Confirmed minus Excused.</summary>
        public int ExpectedCount { get; set; }

        /// <summary>(Present + Late) / Expected, in percent.</summary>
        public double AttendanceRate { get; set; }

        public IList<AttendanceReportRow> Rows { get; set; } = new List<AttendanceReportRow>();
        public DateTime GeneratedAt { get; set; }
    }

    /// <summary>Everything the Absent Participant Report page needs.</summary>
    public class AbsentReportViewModel
    {
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }
        public string Search { get; set; } = string.Empty;

        public ReportEventHeader Event { get; set; }
        public string Message { get; set; }
        public string Notice { get; set; }

        /// <summary>
        /// True once the event has ended: the list is final absentees.
        /// False while it is upcoming or ongoing: the list is "not checked in yet".
        /// </summary>
        public bool IsFinal { get; set; }

        public int ConfirmedCount { get; set; }
        public int ExcusedCount { get; set; }
        public int ExpectedCount { get; set; }

        /// <summary>Final absentees (or, before the event ends, students not checked in yet).</summary>
        public int AbsentCount { get; set; }

        /// <summary>AbsentCount / ExpectedCount, in percent.</summary>
        public double AbsentPercent { get; set; }

        public IList<AttendanceReportRow> Rows { get; set; } = new List<AttendanceReportRow>();
        public DateTime GeneratedAt { get; set; }
    }
}
