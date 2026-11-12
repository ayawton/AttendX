using ASI.Basecode.Services.ServiceModels.Reports;
using System.Collections.Generic;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>
    /// Reports &amp; Records: registration, attendance, absentees, attendance %, event summary,
    /// export and the printable attendance sheet. Read-only.
    /// Every method takes a ReportScope so an organization can only ever see its own events.
    /// When eventId is null, the newest event is used.
    /// </summary>
    public interface IReportService
    {
        /// <summary>
        /// Works out what the signed-in account may see.
        /// isSystemAdmin should be true only when the signed-in role is Admin.
        /// </summary>
        ReportScope ResolveScope(string loginId, bool isSystemAdmin);

        /// <summary>Events for the "choose an event" dropdown, newest first. Drafts are left out.</summary>
        IList<ReportEventOption> GetEventOptions(ReportScope scope);

        /// <summary>status: All, Confirmed, Waitlisted or Cancelled. search: name, student number, email or program.</summary>
        RegistrationReportViewModel GetRegistrationReport(ReportScope scope, int? eventId, string status, string search);

        /// <summary>outcome: All, Present, Late, Excused, Absent or Not checked in.</summary>
        AttendanceReportViewModel GetAttendanceReport(ReportScope scope, int? eventId, string outcome, string search);

        /// <summary>Confirmed registrants who did not attend (before the event ends: not checked in yet).</summary>
        AbsentReportViewModel GetAbsentReport(ReportScope scope, int? eventId, string search);

        /// <summary>view: "events" or "students". sort: "default", "lowest" or "highest".</summary>
        PercentageReportViewModel GetPercentageReport(ReportScope scope, string view, string search, string sort);

        EventSummaryViewModel GetEventSummary(ReportScope scope, int? eventId);

        /// <summary>mode: "signin" (blank sheet to sign) or "record" (who attended).</summary>
        AttendanceSheetViewModel GetAttendanceSheet(ReportScope scope, int? eventId, string mode);

        ReportExportViewModel GetExportPage(ReportScope scope, int? eventId);
    }
}
