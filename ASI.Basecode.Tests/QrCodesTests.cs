using System.Collections.Generic;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    public class QrCodesTests
    {
        [Fact]
        public void NewEventCode_UsesTheExpectedFormat()
        {
            var code = QrCodes.NewEventCode(4);

            Assert.Matches("^EVT-4-[0-9A-F]{12}$", code);
        }

        [Fact]
        public void NewPassCode_UsesTheExpectedFormat()
        {
            var code = QrCodes.NewPassCode(10, 2);

            Assert.Matches("^AXP-10-2-[0-9A-F]{12}$", code);
        }

        [Fact]
        public void GeneratedCodes_AreUnique()
        {
            var codes = new HashSet<string>();
            for (var i = 0; i < 1000; i++)
            {
                codes.Add(QrCodes.NewPassCode(10, 2));
            }

            Assert.Equal(1000, codes.Count);
        }
    }
}
