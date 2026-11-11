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
                model.Message = model.Events.Count == 0
                    ? "There are no events to report on yet."
                    : "That event was not found among your organization's events.";
                return model;
            }

            model.SelectedEventId = ev.Id;
            model.Event = ToHeader(ev, now);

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

        private static ReportEventHeader ToHeader(Event ev, DateTime now)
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
                Capacity = ev.Capacity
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

        private static int StatusOrder(string displayStatus)
        {
            if (displayStatus == StatusConfirmed) return 0;
            if (displayStatus == RegistrationStatuses.Waitlisted) return 1;
            return 2;
        }

        private static bool Contains(string source, string term)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
