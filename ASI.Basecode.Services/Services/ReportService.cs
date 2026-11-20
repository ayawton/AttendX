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
                .Select(e =>
                {
                    var orgName = !string.IsNullOrWhiteSpace(e.Organization?.Name) ? e.Organization.Name.Trim() : "—";
                    var dateText = e.StartTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
                    return new ReportEventOption
                    {
                        Id = e.Id,
                        Title = e.Title,
                        Organization = orgName,
                        Start = e.StartTime,
                        Status = EventRules.EffectiveStatus(e.Status, e.StartTime, e.EndTime, now),
                        Label = orgName != "—"
                            ? e.Title + " (" + orgName + ") · " + dateText
                            : e.Title + " · " + dateText
                    };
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

        // ================================================================ Attendance Percentage

        public PercentageReportViewModel GetPercentageReport(ReportScope scope, string view, string search, string sort)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new PercentageReportViewModel
            {
                View = string.Equals((view ?? string.Empty).Trim(), "students", StringComparison.OrdinalIgnoreCase) ? "students" : "events",
                Search = (search ?? string.Empty).Trim(),
                Sort = NormalizeRateSort(sort),
                ScopeName = scope.OrganizationName,
                GeneratedAt = now
            };

            var events = ScopedEvents(scope).ToList();
            var eventIds = events.Select(e => e.Id).ToList();
            var registrations = _repo.GetRegistrations()
                .Where(r => eventIds.Contains(r.EventId)
                            && (r.Status == RegistrationStatuses.Registered || r.Status == RegistrationStatuses.Confirmed))
                .ToList();
            var byEvent = registrations.GroupBy(r => r.EventId).ToDictionary(g => g.Key, g => g.ToList());

            // ---- One row per event
            var eventRows = new List<EventRateRow>();
            foreach (var ev in events)
            {
                var effective = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, now);
                var regs = byEvent.TryGetValue(ev.Id, out var list) ? list : new List<EventRegistration>();
                var stats = Stats.From(regs, effective);
                eventRows.Add(new EventRateRow
                {
                    EventId = ev.Id,
                    Title = ev.Title,
                    Organization = ev.Organization?.Name ?? "—",
                    Start = ev.StartTime,
                    DateText = ev.StartTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
                    Status = effective,
                    Confirmed = stats.Confirmed,
                    Present = stats.Present,
                    Late = stats.Late,
                    Excused = stats.Excused,
                    Absent = stats.Absent,
                    NotCheckedIn = stats.NotCheckedIn,
                    Expected = stats.Expected,
                    Rate = stats.Rate,
                    HasRate = effective == EventStatuses.Completed || effective == EventStatuses.Ongoing,
                    IsFinal = effective == EventStatuses.Completed
                });
            }

            // Overall numbers only count finished events, so they never change afterwards.
            var finished = eventRows.Where(r => r.IsFinal).ToList();
            model.CompletedEventCount = finished.Count;
            model.TotalExpected = finished.Sum(r => r.Expected);
            model.TotalAttended = finished.Sum(r => r.Present + r.Late);
            model.OverallRate = ReportRules.Percent(model.TotalAttended, model.TotalExpected);

            // ---- One row per student, across finished events only
            var finishedIds = new HashSet<int>(finished.Select(r => r.EventId));
            var orgByEventId = events.ToDictionary(
                e => e.Id,
                e => !string.IsNullOrWhiteSpace(e.Organization?.Name) ? e.Organization.Name.Trim() : null);
            var studentRows = registrations
                .Where(r => finishedIds.Contains(r.EventId))
                .GroupBy(r => r.StudentId)
                .Select(g =>
                {
                    var s = g.First().Student;
                    var outcomes = g.Select(r => ReportRules.AttendanceOutcome(r, EventStatuses.Completed)).ToList();
                    var present = outcomes.Count(o => o == ReportRules.Present);
                    var late = outcomes.Count(o => o == ReportRules.Late);
                    var excused = outcomes.Count(o => o == ReportRules.Excused);
                    var first = (s?.FirstName ?? string.Empty).Trim();
                    var last = (s?.LastName ?? string.Empty).Trim();
                    var orgNames = g
                        .Select(r => orgByEventId.TryGetValue(r.EventId, out var orgName) ? orgName : null)
                        .Where(orgName => !string.IsNullOrWhiteSpace(orgName))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    return new StudentRateRow
                    {
                        StudentNumber = s?.StudentNumber ?? "—",
                        FirstName = first,
                        LastName = last,
                        FullName = (first + " " + last).Trim(),
                        Program = ProgramOf(s),
                        Organization = orgNames.Count > 0 ? string.Join(", ", orgNames) : "—",
                        Email = s?.Email ?? "—",
                        Events = outcomes.Count,
                        Attended = present + late,
                        Late = late,
                        Excused = excused,
                        Absent = outcomes.Count(o => o == ReportRules.Absent),
                        Rate = ReportRules.AttendanceRate(present, late, ReportRules.ExpectedAttendees(outcomes.Count, excused))
                    };
                })
                .ToList();

            // ---- Search
            if (model.Search.Length > 0)
            {
                var q = model.Search;
                eventRows = eventRows.Where(r => Contains(r.Title, q) || Contains(r.Organization, q)).ToList();
                studentRows = studentRows.Where(r =>
                    Contains(r.FullName, q) || Contains(r.StudentNumber, q) ||
                    Contains(r.Email, q) || Contains(r.Program, q) || Contains(r.Organization, q)).ToList();
            }

            // ---- Sort (events without a rate always go last)
            switch (model.Sort)
            {
                case "lowest":
                    eventRows = eventRows.OrderBy(r => r.HasRate ? 0 : 1).ThenBy(r => r.Rate).ThenByDescending(r => r.Start).ToList();
                    studentRows = studentRows.OrderBy(r => r.Rate).ThenBy(r => r.LastName).ThenBy(r => r.FirstName).ToList();
                    break;
                case "highest":
                    eventRows = eventRows.OrderBy(r => r.HasRate ? 0 : 1).ThenByDescending(r => r.Rate).ThenByDescending(r => r.Start).ToList();
                    studentRows = studentRows.OrderByDescending(r => r.Rate).ThenBy(r => r.LastName).ThenBy(r => r.FirstName).ToList();
                    break;
                default:
                    eventRows = eventRows.OrderByDescending(r => r.Start).ToList();
                    studentRows = studentRows.OrderBy(r => r.LastName).ThenBy(r => r.FirstName).ToList();
                    break;
            }

            for (var i = 0; i < eventRows.Count; i++) eventRows[i].RowNumber = i + 1;
            for (var i = 0; i < studentRows.Count; i++) studentRows[i].RowNumber = i + 1;

            model.EventRows = eventRows;
            model.StudentRows = studentRows;
            return model;
        }

        // ================================================================ Event Summary

        public EventSummaryViewModel GetEventSummary(ReportScope scope, int? eventId)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new EventSummaryViewModel
            {
                Events = GetEventOptions(scope),
                GeneratedAt = now
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, "Event summary report");
            var effective = model.Event.Status;
            model.IsFinal = effective == EventStatuses.Completed;
            model.Notice = AttendanceNotice(model.Event);

            model.Description = string.IsNullOrWhiteSpace(ev.Description) ? "No description." : ev.Description.Trim();
            model.CancellationReason = effective == EventStatuses.Cancelled ? ev.CancellationReason : null;
            model.RegistrationDeadlineText = ev.RegistrationDeadline.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            model.AllowWaitlist = ev.AllowWaitlist;

            var registrations = _repo.GetRegistrations().Where(r => r.EventId == ev.Id).ToList();
            var confirmed = registrations.Where(r => RegistrationStatuses.IsConfirmed(r.Status)).ToList();

            // ---- Registration
            model.Capacity = ev.Capacity;
            model.Confirmed = confirmed.Count;
            model.Waitlisted = registrations.Count(r => r.Status == RegistrationStatuses.Waitlisted);
            model.Cancelled = registrations.Count(r => r.Status == RegistrationStatuses.Cancelled);
            model.TotalRegistrations = registrations.Count;
            model.CapacityUsedPercent = ReportRules.Percent(model.Confirmed, ev.Capacity);

            // ---- Attendance
            var stats = Stats.From(confirmed, effective);
            model.Present = stats.Present;
            model.Late = stats.Late;
            model.Excused = stats.Excused;
            model.Absent = stats.Absent;
            model.NotCheckedIn = stats.NotCheckedIn;
            model.Expected = stats.Expected;
            model.AttendanceRate = stats.Rate;
            model.OnTimePercent = ReportRules.Percent(stats.Present, stats.Present + stats.Late);

            // ---- Check-ins (only real arrivals: Present or Late)
            var checkIns = confirmed
                .Where(r => r.Attendance != null
                            && (r.Attendance.Status == ReportRules.Present || r.Attendance.Status == ReportRules.Late))
                .Select(r => r.Attendance)
                .ToList();
            model.EventQrCheckIns = checkIns.Count(a => a.AttendanceMethod == "Event_QR");
            model.PassQrCheckIns = checkIns.Count(a => a.AttendanceMethod == "Individual_QR");
            model.ManualCheckIns = checkIns.Count(a => a.AttendanceMethod == "Manual");
            model.FirstCheckInText = checkIns.Count > 0
                ? checkIns.Min(a => a.CheckInTime).ToString("h:mm tt", CultureInfo.InvariantCulture)
                : "—";
            model.LastCheckInText = checkIns.Count > 0
                ? checkIns.Max(a => a.CheckInTime).ToString("h:mm tt", CultureInfo.InvariantCulture)
                : "—";

            return model;
        }

        // ================================================================ Printable Attendance Sheet

        public AttendanceSheetViewModel GetAttendanceSheet(ReportScope scope, int? eventId, string mode)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new AttendanceSheetViewModel
            {
                Events = GetEventOptions(scope),
                Mode = string.Equals((mode ?? string.Empty).Trim(), "record", StringComparison.OrdinalIgnoreCase) ? "record" : "signin",
                GeneratedAt = now
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, model.Mode == "signin" ? "Attendance sign-in sheet" : "Attendance record");

            var rows = LoadAttendanceRows(ev.Id, model.Event.Status);
            model.Present = rows.Count(r => r.Outcome == ReportRules.Present);
            model.Late = rows.Count(r => r.Outcome == ReportRules.Late);
            model.Excused = rows.Count(r => r.Outcome == ReportRules.Excused);
            model.Absent = rows.Count(r => r.Outcome == ReportRules.Absent);
            model.NotCheckedIn = rows.Count(r => r.Outcome == ReportRules.NotCheckedIn);

            model.Rows = Number(rows.OrderBy(r => r.LastName).ThenBy(r => r.FirstName).ToList());
            model.BlankRows = model.Mode == "signin" ? 10 : 0;
            return model;
        }

        // ================================================================ Export Records page

        public ReportExportViewModel GetExportPage(ReportScope scope, int? eventId)
        {
            EnsureAllowed(scope);
            var now = Clock();

            var model = new ReportExportViewModel
            {
                Events = GetEventOptions(scope),
                ScopeName = scope.OrganizationName
            };

            var ev = FindEvent(scope, eventId ?? model.Events.FirstOrDefault()?.Id);
            if (ev == null)
            {
                model.Message = NoEventMessage(model.Events.Count);
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now, "Export records");
            return model;
        }

        // ================================================================ Helpers

        /// <summary>Attendance counts for a set of confirmed registrations.</summary>
        private sealed class Stats
        {
            public int Confirmed { get; private set; }
            public int Present { get; private set; }
            public int Late { get; private set; }
            public int Excused { get; private set; }
            public int Absent { get; private set; }
            public int NotCheckedIn { get; private set; }
            public int Expected => ReportRules.ExpectedAttendees(Confirmed, Excused);
            public double Rate => ReportRules.AttendanceRate(Present, Late, Expected);

            public static Stats From(IEnumerable<EventRegistration> confirmedRegistrations, string effectiveEventStatus)
            {
                var outcomes = confirmedRegistrations
                    .Select(r => ReportRules.AttendanceOutcome(r, effectiveEventStatus))
                    .ToList();
                return new Stats
                {
                    Confirmed = outcomes.Count,
                    Present = outcomes.Count(o => o == ReportRules.Present),
                    Late = outcomes.Count(o => o == ReportRules.Late),
                    Excused = outcomes.Count(o => o == ReportRules.Excused),
                    Absent = outcomes.Count(o => o == ReportRules.Absent),
                    NotCheckedIn = outcomes.Count(o => o == ReportRules.NotCheckedIn)
                };
            }
        }

        private static string NormalizeRateSort(string sort)
        {
            var s = (sort ?? string.Empty).Trim().ToLowerInvariant();
            return s == "lowest" || s == "highest" ? s : "default";
        }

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
