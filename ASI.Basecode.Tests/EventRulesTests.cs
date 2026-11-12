using System;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class EventRulesTests
    {
        [Theory]
        [InlineData("EVT-4-0AF43263", "EVT-4-0AF43263", true)]
        [InlineData("  evt-4-0af43263  ", "EVT-4-0AF43263", true)]
        [InlineData("https://attendx.example/Attendance/Scan/5?code=AXP-10-2-ABCDEF012345", "AXP-10-2-ABCDEF012345", true)]
        [InlineData("AXP-10-2-ABCDEF012345", "AXP-10-2-000000000000", false)]
        [InlineData("", "EVT-4-0AF43263", false)]
        [InlineData(null, "EVT-4-0AF43263", false)]
        public void CodesMatch_ComparesRawCodeAndUrlForms(string scanned, string expected, bool matches)
        {
            Assert.Equal(matches, EventRules.CodesMatch(scanned, expected));
        }

        [Theory]
        [InlineData("EVT-4-0AF43263", "EVT-4-0AF43263")]
        [InlineData("https://attendx.example/Attendance/Scan/5?code=EVT-4-0AF43263", "EVT-4-0AF43263")]
        public void NormalizeScannedCode_ReturnsTheComparableToken(string scanned, string expected)
        {
            Assert.Equal(expected, EventRules.NormalizeScannedCode(scanned));
        }

        [Fact]
        public void AttendanceStatusFor_AppliesTheGracePeriod()
        {
            var start = new DateTime(2026, 11, 6, 9, 0, 0);

            Assert.Equal("Present", EventRules.AttendanceStatusFor(start, start.AddMinutes(15)));
            Assert.Equal("Late", EventRules.AttendanceStatusFor(start, start.AddMinutes(16)));
        }
    }
}
