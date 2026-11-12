using System;
using System.Collections.Generic;

namespace ASI.Basecode.Services.ServiceModels.Reports
{
    /// <summary>Everything the Registration Report page needs.</summary>
    public class RegistrationReportViewModel
    {
        // ---- Filters (what the user picked)
        public IList<ReportEventOption> Events { get; set; } = new List<ReportEventOption>();
        public int? SelectedEventId { get; set; }

        /// <summary>All, Confirmed, Waitlisted or Cancelled.</summary>
        public string StatusFilter { get; set; } = "All";
        public string Search { get; set; } = string.Empty;

        // ---- Event header (null when there is no event to show)
        public ReportEventHeader Event { get; set; }

        /// <summary>Shown instead of the table when something is wrong, e.g. the event is not in your organization.</summary>
        public string Message { get; set; }

        // ---- Totals for the whole event, ignoring the filters
        public int ConfirmedCount { get; set; }
        public int WaitlistedCount { get; set; }
        public int CancelledCount { get; set; }
        public int TotalCount { get; set; }

        /// <summary>Confirmed registrations as a percentage of capacity.</summary>
        public double CapacityUsedPercent { get; set; }

        // ---- Table rows, after the filters
        public IList<RegistrationReportRow> Rows { get; set; } = new List<RegistrationReportRow>();

        public DateTime GeneratedAt { get; set; }
    }

    public class RegistrationReportRow
    {
        public int RowNumber { get; set; }
        public int RegistrationId { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string Program { get; set; }

        /// <summary>Confirmed, Waitlisted or Cancelled ("Registered" is shown as Confirmed).</summary>
        public string Status { get; set; }

        public DateTime RegisteredOn { get; set; }
        public string RegisteredOnText { get; set; }

        /// <summary>Empty unless the registration was cancelled.</summary>
        public string CancelledOnText { get; set; }
        public string CancellationReason { get; set; }
    }
}
