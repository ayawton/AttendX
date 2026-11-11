using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Reports;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// Reports &amp; Records module. Only reads data.
    /// Times are server local time (PHT), the same as the rest of the app (DateTime.Now).
    /// </summary>
    public class ReportService : IReportService
    {
        private const string DateTimeFormat = "MMM d, yyyy · h:mm tt";
        private const string StatusAll = "All";
        private const string StatusConfirmed = "Confirmed";

        /// <summary>Attendance outcomes in the order the reports list them.</summary>
        private static readonly string[] OutcomeOrder =
        {
            ReportRules.Present, ReportRules.Late, ReportRules.Excused, ReportRules.Absent, ReportRules.NotCheckedIn
        };

        private readonly IReportRepository _repo;

        public ReportService(IReportRepository repo)
        {
            _repo = repo;
        }

        /// <summary>Clock used by every rule; tests can replace it.</summary>
        public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        // ================================================================ Scope

        public ReportScope ResolveScope(string loginId, bool isSystemAdmin)
        {
            if (isSystemAdmin)
            {
                return ReportScope.SystemWide();
            }
            if (string.IsNullOrWhiteSpace(loginId))
            {
                return ReportScope.Denied();
            }

            var clean = loginId.Trim();
            var upper = clean.ToUpperInvariant();

            // 1. Organization account (e.g. ORG-BSCS-1004).
            var org = _repo.GetOrganizations().FirstOrDefault(o =>
                o.OrganizationId != null &&
                o.OrganizationId.ToUpper() == upper &&
                o.Status == "Active");
            if (org != null)
            {
                return ReportScope.ForOrganization(org.Id, org.Name);
            }

            // 2. Student who is active Admin / Officer / Staff of an organization.
            var user = _repo.GetUsers().FirstOrDefault(u => u.StudentNumber == clean && u.Status == "Active");
            if (user == null)
            {
                return ReportScope.Denied();
            }

            var staffRoles = ReportRules.StaffRoles;
            var membership = _repo.GetOrganizationMembers()
                .Where(m => m.UserId == user.Id && m.Status == "Active" && staffRoles.Contains(m.MemberRole))
                .Select(m => new { m.OrganizationId, m.MemberRole })
                .ToList()
                .OrderBy(m => Array.IndexOf(staffRoles, m.MemberRole))
                .FirstOrDefault();
            if (membership == null)
            {
                return ReportScope.Denied();
            }

            var memberOrg = _repo.GetOrganizations()
                .FirstOrDefault(o => o.Id == membership.OrganizationId && o.Status == "Active");

            // No fallback to "some other organization": if we can't tell, show nothing.
            return memberOrg == null
                ? ReportScope.Denied()
                : ReportScope.ForOrganization(memberOrg.Id, memberOrg.Name);
        }

        // ================================================================ Event dropdown

        public IList<ReportEventOption> GetEventOptions(ReportScope scope)
        {
            EnsureAllowed(scope);
            var now = Clock();

            return ScopedEvents(scope)
                .OrderByDescending(e => e.StartTime)
                .ToList()
                .Select(e => new ReportEventOption
                {
                    Id = e.Id,
                    Title = e.Title,
                    Start = e.StartTime,
                    Status = EventRules.EffectiveStatus(e.Status, e.StartTime, e.EndTime, now),
                    Label = e.Title + " · " + e.StartTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
                })
                .ToList();
        }

        // ================================================================ Registration Report

        public RegistrationReportViewModel GetRegistrationReport(ReportScope scope, int? eventId, string status, string search)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new RegistrationReportViewModel
            {
                Events = GetEventOptions(scope),
                StatusFilter = NormalizeRegistrationFilter(status),
                Search = (search ?? string.Empty).Trim(),
                GeneratedAt = now
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, "Registration report");

            var registrations = _repo.GetRegistrations()
                .Where(r => r.EventId == ev.Id)
                .ToList();

            // Totals are for the whole event, whatever the filters are.
            model.ConfirmedCount = registrations.Count(r => RegistrationStatuses.IsConfirmed(r.Status));
            model.WaitlistedCount = registrations.Count(r => r.Status == RegistrationStatuses.Waitlisted);
            model.CancelledCount = registrations.Count(r => r.Status == RegistrationStatuses.Cancelled);
            model.TotalCount = registrations.Count;
            model.CapacityUsedPercent = ReportRules.Percent(model.ConfirmedCount, ev.Capacity);

            IEnumerable<RegistrationReportRow> rows = registrations.Select(ToRegistrationRow);

            if (model.StatusFilter != StatusAll)
            {
                rows = rows.Where(r => r.Status == model.StatusFilter);
            }
            if (model.Search.Length > 0)
            {
                var q = model.Search;
                rows = rows.Where(r =>
                    Contains(r.FullName, q) || Contains(r.StudentNumber, q) ||
                    Contains(r.Email, q) || Contains(r.Program, q));
            }

            // Confirmed first (A–Z), then the waitlist in queue order, then cancelled (A–Z).
            model.Rows = rows
                .OrderBy(r => StatusOrder(r.Status))
                .ThenBy(r => r.Status == RegistrationStatuses.Waitlisted ? r.RegisteredOn.Ticks : 0)
                .ThenBy(r => r.LastName)
                .ThenBy(r => r.FirstName)
                .ToList();

            for (var i = 0; i < model.Rows.Count; i++)
            {
                model.Rows[i].RowNumber = i + 1;
            }

            return model;
        }

        // ================================================================ Attendance Report

        public AttendanceReportViewModel GetAttendanceReport(ReportScope scope, int? eventId, string outcome, string search)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new AttendanceReportViewModel
            {
                Events = GetEventOptions(scope),
                OutcomeFilter = NormalizeOutcomeFilter(outcome),
                Search = (search ?? string.Empty).Trim(),
                GeneratedAt = now
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, "Attendance report");
            model.IsFinal = model.Event.Status == EventStatuses.Completed;
            model.Notice = AttendanceNotice(model.Event);

            var all = LoadAttendanceRows(ev.Id, model.Event.Status);

            // Totals are for the whole event, whatever the filters are.
            model.ConfirmedCount = all.Count;
            model.PresentCount = all.Count(r => r.Outcome == ReportRules.Present);
            model.LateCount = all.Count(r => r.Outcome == ReportRules.Late);
            model.ExcusedCount = all.Count(r => r.Outcome == ReportRules.Excused);
            model.AbsentCount = all.Count(r => r.Outcome == ReportRules.Absent);
            model.NotCheckedInCount = all.Count(r => r.Outcome == ReportRules.NotCheckedIn);
            model.ExpectedCount = ReportRules.ExpectedAttendees(model.ConfirmedCount, model.ExcusedCount);
            model.AttendanceRate = ReportRules.AttendanceRate(model.PresentCount, model.LateCount, model.ExpectedCount);

            IEnumerable<AttendanceReportRow> rows = all;
            if (model.OutcomeFilter != StatusAll)
            {
                rows = rows.Where(r => r.Outcome == model.OutcomeFilter);
            }
            rows = ApplyPersonSearch(rows, model.Search);

            model.Rows = Number(rows
                .OrderBy(r => OutcomeRank(r.Outcome))
                .ThenBy(r => r.LastName)
                .ThenBy(r => r.FirstName)
                .ToList());

            return model;
        }

        // ================================================================ Absent Participant Report

        public AbsentReportViewModel GetAbsentReport(ReportScope scope, int? eventId, string search)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new AbsentReportViewModel
            {
                Events = GetEventOptions(scope),
                Search = (search ?? string.Empty).Trim(),
                GeneratedAt = now
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, "Absent participant report");

            var effective = model.Event.Status;
            model.IsFinal = effective == EventStatuses.Completed;

            var all = LoadAttendanceRows(ev.Id, effective);
            model.ConfirmedCount = all.Count;
            model.ExcusedCount = all.Count(r => r.Outcome == ReportRules.Excused);
            model.ExpectedCount = ReportRules.ExpectedAttendees(model.ConfirmedCount, model.ExcusedCount);

            List<AttendanceReportRow> absentees;
            if (effective == EventStatuses.Cancelled)
            {
                absentees = new List<AttendanceReportRow>();
                model.Notice = "This event was cancelled, so nobody is counted as absent.";
            }
            else if (model.IsFinal)
            {
                absentees = all.Where(r => r.Outcome == ReportRules.Absent).ToList();
            }
            else
            {
                // Before the event ends nobody is absent yet: show who still has not checked in.
                absentees = all.Where(r => r.Outcome == ReportRules.NotCheckedIn
                                           || r.Outcome == ReportRules.Absent).ToList();
                model.Notice = "This event has not ended yet. The list shows confirmed participants who have not checked in. "
                    + "They are counted as absent automatically after "
                    + model.Event.End.ToString(DateTimeFormat, CultureInfo.InvariantCulture) + ".";
            }

            model.AbsentCount = absentees.Count;
            model.AbsentPercent = ReportRules.Percent(model.AbsentCount, model.ExpectedCount);

            model.Rows = Number(ApplyPersonSearch(absentees, model.Search)
                .OrderBy(r => r.LastName)
                .ThenBy(r => r.FirstName)
                .ToList());

            return model;
        }

        // ================================================================ Helpers

        private static void EnsureAllowed(ReportScope scope)
        {
            if (scope == null || !scope.IsAllowed)
            {
                throw new UnauthorizedAccessException("This account cannot view reports.");
            }
        }

        /// <summary>Events this scope may see. Drafts never appear in reports.</summary>
        private IQueryable<Event> ScopedEvents(ReportScope scope)
        {
            var query = _repo.GetEvents().Where(e => e.Status != EventStatuses.Draft);
            if (!scope.IsSystemWide)
            {
                var orgId = scope.OrganizationId.Value;
                query = query.Where(e => e.OrganizationId == orgId);
            }
            return query;
        }

        /// <summary>Returns null when the event does not exist or belongs to another organization.</summary>
        private Event FindEvent(ReportScope scope, int? eventId)
        {
            if (!eventId.HasValue)
            {
                return null;
            }
            var id = eventId.Value;
            return ScopedEvents(scope).FirstOrDefault(e => e.Id == id);
        }

        private static string NoEventMessage(int eventCount)
        {
            return eventCount == 0
                ? "There are no events to report on yet."
                : "That event was not found among your organization's events.";
        }

        /// <summary>Confirmed registrations of one event, each with its attendance outcome.</summary>
        private List<AttendanceReportRow> LoadAttendanceRows(int eventId, string effectiveEventStatus)
        {
            return _repo.GetRegistrations()
                .Where(r => r.EventId == eventId
                            && (r.Status == RegistrationStatuses.Registered || r.Status == RegistrationStatuses.Confirmed))
                .ToList()
                .Select(r => ToAttendanceRow(r, effectiveEventStatus))
                .ToList();
        }

        private static AttendanceReportRow ToAttendanceRow(EventRegistration r, string effectiveEventStatus)
        {
            var s = r.Student;
            var first = (s?.FirstName ?? string.Empty).Trim();
            var last = (s?.LastName ?? string.Empty).Trim();
            var outcome = ReportRules.AttendanceOutcome(r, effectiveEventStatus);
            var a = r.Attendance;
            var autoAbsent = a == null && outcome == ReportRules.Absent;

            return new AttendanceReportRow
            {
                RegistrationId = r.Id,
                StudentNumber = s?.StudentNumber ?? "—",
                FirstName = first,
                LastName = last,
                FullName = (first + " " + last).Trim(),
                Email = s?.Email ?? "—",
                Phone = string.IsNullOrWhiteSpace(s?.PhoneNumber) ? "—" : s.PhoneNumber,
                Program = ProgramOf(s),
                Outcome = outcome,
                IsAutoAbsent = autoAbsent,
                CheckInTime = a?.CheckInTime,
                CheckInTimeText = a != null && outcome != ReportRules.Absent && outcome != ReportRules.Excused
                    ? a.CheckInTime.ToString(DateTimeFormat, CultureInfo.InvariantCulture)
                    : "—",
                Method = MethodLabel(a?.AttendanceMethod),
                Notes = autoAbsent
                    ? "No check-in recorded"
                    : (string.IsNullOrWhiteSpace(a?.Notes) ? string.Empty : a.Notes.Trim())
            };
        }

        private static string AttendanceNotice(ReportEventHeader ev)
        {
            if (ev.Status == EventStatuses.Cancelled)
            {
                return "This event was cancelled, so no attendance is expected.";
            }
            if (ev.Status != EventStatuses.Completed)
            {
                return "This event has not ended yet, so these numbers can still change. Participants without a check-in "
                    + "are counted as absent automatically after " + ev.End.ToString(DateTimeFormat, CultureInfo.InvariantCulture) + ".";
            }
            return null;
        }

        private static IEnumerable<AttendanceReportRow> ApplyPersonSearch(IEnumerable<AttendanceReportRow> rows, string q)
        {
            if (string.IsNullOrEmpty(q))
            {
                return rows;
            }
            return rows.Where(r =>
                Contains(r.FullName, q) || Contains(r.StudentNumber, q) ||
                Contains(r.Email, q) || Contains(r.Program, q));
        }

        private static List<AttendanceReportRow> Number(List<AttendanceReportRow> rows)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].RowNumber = i + 1;
            }
            return rows;
        }

        private static ReportEventHeader ToHeader(Event ev, DateTime now, string reportName)
        {
            return new ReportEventHeader
            {
                Id = ev.Id,
                Title = ev.Title,
                Organization = ev.Organization?.Name ?? "—",
                Category = string.IsNullOrWhiteSpace(ev.Category) ? "General" : ev.Category,
                Venue = ev.Venue,
                Start = ev.StartTime,
                End = ev.EndTime,
                ScheduleText = ScheduleText(ev.StartTime, ev.EndTime),
                Status = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, now),
                Capacity = ev.Capacity,
                ReportName = reportName,
                GeneratedAt = now
            };
        }

        private static RegistrationReportRow ToRegistrationRow(EventRegistration r)
        {
            var s = r.Student;
            var first = (s?.FirstName ?? string.Empty).Trim();
            var last = (s?.LastName ?? string.Empty).Trim();

            return new RegistrationReportRow
            {
                RegistrationId = r.Id,
                StudentNumber = s?.StudentNumber ?? "—",
                FirstName = first,
                LastName = last,
                FullName = (first + " " + last).Trim(),
                Email = s?.Email ?? "—",
                Program = ProgramOf(s),
                Status = RegistrationStatuses.Display(r.Status),
                RegisteredOn = r.CreatedTime,
                RegisteredOnText = r.CreatedTime.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
                CancelledOnText = r.CancelledAt.HasValue
                    ? r.CancelledAt.Value.ToString(DateTimeFormat, CultureInfo.InvariantCulture)
                    : string.Empty,
                CancellationReason = r.CancellationReason ?? string.Empty
            };
        }

        private static string ProgramOf(User u)
        {
            if (u == null) return "—";
            if (!string.IsNullOrWhiteSpace(u.Program)) return u.Program;
            if (!string.IsNullOrWhiteSpace(u.AcademicProgram)) return u.AcademicProgram;
            return "—";
        }

        private static string MethodLabel(string method)
        {
            switch (method)
            {
                case "Event_QR": return "Event QR";
                case "Individual_QR": return "Pass QR";
                case "Manual": return "Manual";
                default: return "—";
            }
        }

        /// <summary>"Nov 6, 2026 · 9:00 AM – 5:00 PM", or both full dates when it spans days.</summary>
        private static string ScheduleText(DateTime start, DateTime end)
        {
            var inv = CultureInfo.InvariantCulture;
            return start.Date == end.Date
                ? start.ToString("MMM d, yyyy · h:mm tt", inv) + " – " + end.ToString("h:mm tt", inv)
                : start.ToString(DateTimeFormat, inv) + " – " + end.ToString(DateTimeFormat, inv);
        }

        private static string NormalizeRegistrationFilter(string status)
        {
            var s = (status ?? string.Empty).Trim();
            if (string.Equals(s, StatusConfirmed, StringComparison.OrdinalIgnoreCase)) return StatusConfirmed;
            if (string.Equals(s, RegistrationStatuses.Waitlisted, StringComparison.OrdinalIgnoreCase)) return RegistrationStatuses.Waitlisted;
            if (string.Equals(s, RegistrationStatuses.Cancelled, StringComparison.OrdinalIgnoreCase)) return RegistrationStatuses.Cancelled;
            return StatusAll;
        }

        private static string NormalizeOutcomeFilter(string outcome)
        {
            var s = (outcome ?? string.Empty).Trim();
            var match = OutcomeOrder.FirstOrDefault(o => string.Equals(o, s, StringComparison.OrdinalIgnoreCase));
            return match ?? StatusAll;
        }

        private static int StatusOrder(string displayStatus)
        {
            if (displayStatus == StatusConfirmed) return 0;
            if (displayStatus == RegistrationStatuses.Waitlisted) return 1;
            return 2;
        }

        private static int OutcomeRank(string outcome)
        {
            var i = Array.IndexOf(OutcomeOrder, outcome);
            return i < 0 ? OutcomeOrder.Length : i;
        }

        private static bool Contains(string source, string term)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
