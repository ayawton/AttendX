using System;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class EventRulesTests
    {
        [Theory]
        [InlineData("AXP-10-2-ABCDEF012345", "AXP-10-2-ABCDEF012345")]
        [InlineData("https://attendx.example/Organizer/CheckInPass?code=AXP-10-2-ABCDEF012345", "AXP-10-2-ABCDEF012345")]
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
