using System;

namespace ASI.Basecode.Services.ServiceModels.Reports
{
    /// <summary>One entry in the "choose an event" dropdown that every report uses.</summary>
    public class ReportEventOption
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public DateTime Start { get; set; }
        public string Status { get; set; }

        /// <summary>"Pacucoa Orientation · Nov 6, 2026"</summary>
        public string Label { get; set; }
    }

    /// <summary>The event details shown (and printed) at the top of every report.</summary>
    public class ReportEventHeader
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Organization { get; set; }
        public string Category { get; set; }
        public string Venue { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }

        /// <summary>"Nov 6, 2026 · 9:00 AM – 5:00 PM"</summary>
        public string ScheduleText { get; set; }

        /// <summary>Clock-aware status (an event past its end time shows as Completed).</summary>
        public string Status { get; set; }

        public int Capacity { get; set; }

        /// <summary>"Registration report", "Attendance report"... printed above the title on paper.</summary>
        public string ReportName { get; set; }

        public DateTime GeneratedAt { get; set; }
    }
}
