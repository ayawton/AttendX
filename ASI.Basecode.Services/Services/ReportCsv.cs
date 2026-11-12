using ASI.Basecode.Services.ServiceModels.Reports;
using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// Export Records: turns report models into CSV files that open in Excel or Google Sheets.
    /// Same approach as AdminController.ExportLogs (UTF-8 with BOM, every cell quoted,
    /// cells starting with = + - @ are made safe so a spreadsheet cannot run them as formulas).
    /// Each method returns null when there is no event to export.
    /// </summary>
    public static class ReportCsv
    {
        private const string IsoDateTime = "yyyy-MM-dd HH:mm";

        public static ReportCsvFile Registrations(RegistrationReportViewModel m)
        {
            if (m?.Event == null) return null;

            var csv = new Builder("#", "Event", "Event date", "Student ID", "Last name", "First name", "Program", "Email",
                                  "Registration status", "Registered on", "Cancelled on", "Cancellation reason");
            foreach (var r in m.Rows)
            {
                csv.Row(N(r.RowNumber), m.Event.Title, Date(m.Event.Start), r.StudentNumber, r.LastName, r.FirstName,
                        r.Program, r.Email, r.Status, r.RegisteredOn.ToString(IsoDateTime, CultureInfo.InvariantCulture),
                        r.CancelledOnText, r.CancellationReason);
            }
            return csv.ToFile("registrations", m.Event.Title, m.GeneratedAt);
        }

        public static ReportCsvFile Attendance(AttendanceReportViewModel m)
        {
            if (m?.Event == null) return null;

            var csv = new Builder("#", "Event", "Event date", "Student ID", "Last name", "First name", "Program", "Email",
                                  "Attendance", "Check-in time", "Method", "Notes");
            foreach (var r in m.Rows)
            {
                csv.Row(N(r.RowNumber), m.Event.Title, Date(m.Event.Start), r.StudentNumber, r.LastName, r.FirstName,
                        r.Program, r.Email, r.Outcome, CheckIn(r), r.Method, r.Notes);
            }
            return csv.ToFile("attendance", m.Event.Title, m.GeneratedAt);
        }

        public static ReportCsvFile Absent(AbsentReportViewModel m)
        {
            if (m?.Event == null) return null;

            var csv = new Builder("#", "Event", "Event date", "Student ID", "Last name", "First name", "Program", "Email",
                                  "Phone", "Status", "Notes");
            foreach (var r in m.Rows)
            {
                csv.Row(N(r.RowNumber), m.Event.Title, Date(m.Event.Start), r.StudentNumber, r.LastName, r.FirstName,
                        r.Program, r.Email, r.Phone, r.Outcome, r.Notes);
            }
            return csv.ToFile("absent", m.Event.Title, m.GeneratedAt);
        }

        public static ReportCsvFile EventRates(PercentageReportViewModel m)
        {
            if (m == null) return null;

            var csv = new Builder("#", "Event", "Organization", "Event date", "Status", "Confirmed", "Present", "Late",
                                  "Excused", "Absent", "Not checked in", "Expected", "Attendance %");
            foreach (var r in m.EventRows)
            {
                csv.Row(N(r.RowNumber), r.Title, r.Organization, Date(r.Start), r.Status, N(r.Confirmed), N(r.Present),
                        N(r.Late), N(r.Excused), N(r.Absent), N(r.NotCheckedIn), N(r.Expected),
                        r.HasRate ? Pct(r.Rate) : string.Empty);
            }
            return csv.ToFile("attendance-by-event", m.ScopeName, m.GeneratedAt);
        }

        public static ReportCsvFile StudentRates(PercentageReportViewModel m)
        {
            if (m == null) return null;

            var csv = new Builder("#", "Student ID", "Last name", "First name", "Program", "Email", "Completed events",
                                  "Attended", "Late", "Excused", "Absent", "Attendance %");
            foreach (var r in m.StudentRows)
            {
                csv.Row(N(r.RowNumber), r.StudentNumber, r.LastName, r.FirstName, r.Program, r.Email, N(r.Events),
                        N(r.Attended), N(r.Late), N(r.Excused), N(r.Absent), Pct(r.Rate));
            }
            return csv.ToFile("attendance-by-student", m.ScopeName, m.GeneratedAt);
        }

        // ------------------------------------------------------------------ helpers

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Pct(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
        private static string Date(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static string CheckIn(AttendanceReportRow r)
        {
            return r.CheckInTime.HasValue && r.CheckInTimeText != "—"
                ? r.CheckInTime.Value.ToString(IsoDateTime, CultureInfo.InvariantCulture)
                : string.Empty;
        }

        private sealed class Builder
        {
            private readonly StringBuilder _sb = new StringBuilder();

            public Builder(params string[] headers)
            {
                Row(headers);
            }

            public void Row(params string[] cells)
            {
                _sb.AppendLine(string.Join(",", cells.Select(Cell)));
            }

            public ReportCsvFile ToFile(string kind, string title, DateTime generatedAt)
            {
                var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(_sb.ToString())).ToArray();
                return new ReportCsvFile
                {
                    Content = bytes,
                    FileName = "attendx-" + kind + "-" + Slug(title) + "-"
                               + generatedAt.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
                };
            }

            private static string Cell(string value)
            {
                var text = value ?? string.Empty;
                if (text == "—") text = string.Empty;
                // Stop spreadsheet programs from running text that starts like a formula.
                if (text.Length > 0 && "=+-@".IndexOf(text[0]) >= 0) text = "'" + text;
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            }

            /// <summary>"Pacucoa Orientation!" becomes "pacucoa-orientation".</summary>
            private static string Slug(string title)
            {
                var sb = new StringBuilder();
                foreach (var ch in (title ?? "report").ToLowerInvariant())
                {
                    if (char.IsLetterOrDigit(ch) && ch < 128) sb.Append(ch);
                    else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                }
                var slug = sb.ToString().Trim('-');
                if (slug.Length > 40) slug = slug.Substring(0, 40).Trim('-');
                return slug.Length == 0 ? "report" : slug;
            }
        }
    }
}
