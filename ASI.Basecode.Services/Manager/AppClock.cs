using System;

namespace ASI.Basecode.Services.Manager
{
    /// <summary>
    /// The single source of "now" for attendance rules and timestamps. Events are scheduled in
    /// Philippine time, so the app must keep using PHT even when it is hosted on a server whose
    /// local timezone is UTC or anything else.
    /// </summary>
    public static class AppClock
    {
        private static readonly TimeZoneInfo Zone = ResolveZone();

        /// <summary>Current date and time in the application timezone (PHT by default).</summary>
        public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

        private static TimeZoneInfo ResolveZone()
        {
            var configured = Environment.GetEnvironmentVariable("ATTENDX_TIMEZONE");
            var found = TryFind(configured) ?? TryFind("Asia/Manila") ?? TryFind("Singapore Standard Time");
            return found ?? TimeZoneInfo.Local;
        }

        private static TimeZoneInfo TryFind(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
            }
            catch (TimeZoneNotFoundException)
            {
                return null;
            }
            catch (InvalidTimeZoneException)
            {
                return null;
            }
        }
    }
}
