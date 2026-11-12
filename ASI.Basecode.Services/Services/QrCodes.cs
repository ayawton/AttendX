using System;
using System.Globalization;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// Creates the opaque values encoded in AttendX QR codes. Kept in one place so the pass shown to
    /// students, the event QR shown at the venue, and the codes the organizer scanner accepts always
    /// use the same format.
    /// </summary>
    public static class QrCodes
    {
        /// <summary>Shared check-in code displayed at the venue for one event.</summary>
        public static string NewEventCode(int organizationId)
        {
            return "EVT-" + organizationId.ToString(CultureInfo.InvariantCulture) + "-" + Token(12);
        }

        /// <summary>Unique pass code for one student's registration in one event.</summary>
        public static string NewPassCode(int eventId, int studentId)
        {
            return "AXP-" + eventId.ToString(CultureInfo.InvariantCulture)
                   + "-" + studentId.ToString(CultureInfo.InvariantCulture)
                   + "-" + Token(12);
        }

        /// <summary>48 bits of randomness, which is enough to make guessing a pass impractical.</summary>
        private static string Token(int chars)
        {
            return Guid.NewGuid().ToString("N").Substring(0, chars).ToUpperInvariant();
        }
    }
}
