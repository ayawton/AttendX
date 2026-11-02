using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    /// <summary>Event statuses (WBS: Draft, Published, Registration Open, Registration Closed, Ongoing, Completed, Cancelled).</summary>
    public static class EventStatuses
    {
        public const string Draft = "Draft";
        public const string Published = "Published";
        public const string RegistrationOpen = "Registration Open";
        public const string RegistrationClosed = "Registration Closed";
        public const string Ongoing = "Ongoing";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";

        /// <summary>Statuses that students may see while browsing.</summary>
        public static readonly string[] Browsable = { Published, RegistrationOpen, RegistrationClosed, Ongoing };
    }

    /// <summary>Registration statuses. "Confirmed" is accepted as a synonym of "Registered" (Step 4 naming).</summary>
    public static class RegistrationStatuses
    {
        public const string Registered = "Registered";
        public const string Confirmed = "Confirmed";
        public const string Waitlisted = "Waitlisted";
        public const string Cancelled = "Cancelled";

        public static bool IsConfirmed(string status) => status == Registered || status == Confirmed;

        /// <summary>The wording shown to students.</summary>
        public static string Display(string status) => IsConfirmed(status) ? "Confirmed" : status;
    }

    /// <summary>Result of asking "can this student register for this event right now?".</summary>
    public class RegistrationAvailability
    {
        public bool CanRegister { get; set; }
        public string Reason { get; set; }
    }

    /// <summary>
    /// Business rules for events that do not need the database, so they can be unit tested on their own.
    /// </summary>
    public static class EventRules
    {
        /// <summary>A check-in later than this many minutes after the start is recorded as Late.</summary>
        public const int LateGraceMinutes = 15;

        /// <summary>Reminder notifications are created when an event starts within this many hours.</summary>
        public const int ReminderHours = 24;

        /// <summary>
        /// The status to show and enforce, taking the clock into account. Admins change the stored status, but
        /// until the admin module exists an event that has started is treated as Ongoing and one that has ended as Completed.
        /// </summary>
        public static string EffectiveStatus(string stored, DateTime start, DateTime end, DateTime now)
        {
            if (stored == EventStatuses.Draft || stored == EventStatuses.Cancelled || stored == EventStatuses.Completed)
            {
                return stored;
            }
            if (now >= end)
            {
                return EventStatuses.Completed;
            }
            if (stored == EventStatuses.Ongoing || now >= start)
            {
                return EventStatuses.Ongoing;
            }
            return stored;
        }

        public static RegistrationAvailability GetAvailability(string stored, DateTime start, DateTime end, DateTime deadline, DateTime now)
        {
            var effective = EffectiveStatus(stored, start, end, now);
            switch (effective)
            {
                case EventStatuses.Draft:
                    return Closed("This event is not open for registration yet.");
                case EventStatuses.Cancelled:
                    return Closed("This event has been cancelled.");
                case EventStatuses.Completed:
                    return Closed("This event has ended.");
                case EventStatuses.Ongoing:
                    return Closed("This event has already started, so registration is closed.");
                case EventStatuses.RegistrationClosed:
                    return Closed("Registration is closed for this event.");
            }
            if (now > deadline)
            {
                return Closed("The registration deadline has passed.");
            }
            return new RegistrationAvailability { CanRegister = true };
        }

        /// <summary>Present when checking in on time, Late after the grace period.</summary>
        public static string AttendanceStatusFor(DateTime start, DateTime checkIn)
        {
            return checkIn > start.AddMinutes(LateGraceMinutes) ? "Late" : "Present";
        }

        /// <summary>"38 places left", "1 place left" or "Full - waitlist open".</summary>
        public static string AvailabilityText(int capacity, int registered)
        {
            var left = Math.Max(0, capacity - registered);
            if (left == 0)
            {
                return "Full · waitlist open";
            }
            return left == 1 ? "1 place left" : left.ToString(CultureInfo.InvariantCulture) + " places left";
        }

        /// <summary>Splits a title into at most three short lines for the card cover.</summary>
        public static string[] CoverLines(string title, int maxLineLength = 18)
        {
            var words = (title ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var lines = new List<string>();
            var current = string.Empty;
            foreach (var word in words)
            {
                if (current.Length == 0)
                {
                    current = word;
                }
                else if (current.Length + 1 + word.Length <= maxLineLength)
                {
                    current += " " + word;
                }
                else
                {
                    lines.Add(current);
                    current = word;
                }
            }
            if (current.Length > 0)
            {
                lines.Add(current);
            }
            if (lines.Count > 3)
            {
                var rest = string.Join(" ", lines.Skip(2));
                lines = lines.Take(2).ToList();
                lines.Add(rest);
            }
            return lines.Count == 0 ? new[] { string.Empty } : lines.ToArray();
        }

        /// <summary>Alternates the two cover colours used by the design.</summary>
        public static string CoverTone(int eventId) => eventId % 2 == 0 ? "grey" : "mint";

        /// <summary>One agenda item per line; blank lines and bullet characters are ignored.</summary>
        public static IList<string> ParseAgenda(string agenda)
        {
            if (string.IsNullOrWhiteSpace(agenda))
            {
                return new List<string>();
            }
            return agenda
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim().TrimStart('-', '*', '•').Trim())
                .Where(line => line.Length > 0)
                .ToList();
        }

        /// <summary>A scanned QR may be the bare code or a URL ending in the code; this returns the comparable token.</summary>
        public static string NormalizeScannedCode(string scanned)
        {
            var value = (scanned ?? string.Empty).Trim();
            var cut = value.LastIndexOfAny(new[] { '/', '=', ':' });
            return cut >= 0 && cut < value.Length - 1 ? value.Substring(cut + 1) : value;
        }

        public static bool CodesMatch(string scanned, string expected)
        {
            if (string.IsNullOrWhiteSpace(scanned) || string.IsNullOrWhiteSpace(expected))
            {
                return false;
            }
            var exp = expected.Trim();
            return string.Equals(scanned.Trim(), exp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(NormalizeScannedCode(scanned), exp, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>"Just now", "5 minutes ago", "3 hours ago", "2 days ago", otherwise the date.</summary>
        public static string RelativeTime(DateTime time, DateTime now)
        {
            var diff = now - time;
            if (diff.TotalSeconds < 60) return "Just now";
            if (diff.TotalMinutes < 60) return Plural((int)diff.TotalMinutes, "minute") + " ago";
            if (diff.TotalHours < 24) return Plural((int)diff.TotalHours, "hour") + " ago";
            if (diff.TotalDays < 7) return Plural((int)diff.TotalDays, "day") + " ago";
            return time.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        public static string Initials(string firstName, string lastName)
        {
            var first = (firstName ?? string.Empty).Trim();
            var last = (lastName ?? string.Empty).Trim();
            var a = first.Length > 0 ? char.ToUpperInvariant(first[0]).ToString() : string.Empty;
            var b = last.Length > 0 ? char.ToUpperInvariant(last[0]).ToString() : string.Empty;
            var result = a + b;
            return result.Length > 0 ? result : "?";
        }

        /// <summary>Splits "Juan dela Cruz" into first "Juan dela" and last "Cruz". Needs at least two words.</summary>
        public static bool TrySplitName(string fullName, out string first, out string last)
        {
            first = last = null;
            var parts = (fullName ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return false;
            }
            last = parts[parts.Length - 1];
            first = string.Join(" ", parts.Take(parts.Length - 1));
            return true;
        }

        private static string Plural(int n, string unit) => n.ToString(CultureInfo.InvariantCulture) + " " + unit + (n == 1 ? string.Empty : "s");

        private static RegistrationAvailability Closed(string reason) => new RegistrationAvailability { CanRegister = false, Reason = reason };
    }
}
