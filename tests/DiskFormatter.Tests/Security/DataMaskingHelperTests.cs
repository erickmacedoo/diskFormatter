using DiskFormatter.Core.Security;
using Xunit;

namespace DiskFormatter.Tests.Security
{
    public sealed class DataMaskingHelperTests
    {
        [Fact]
        public void MaskSerial_DoesNotExposeRawSerialAndIsDeterministic()
        {
            const string rawSerial = "S4EVNX0M123456A";

            string masked1 = DataMaskingHelper.MaskSerial(rawSerial);
            string masked2 = DataMaskingHelper.MaskSerial(rawSerial);

            Assert.Equal(masked1, masked2);
            Assert.StartsWith("ID-", masked1);
            Assert.DoesNotContain(rawSerial, masked1);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void MaskSerial_EmptyOrNull_ReturnsAnonymousFallback(string? input)
        {
            string masked = DataMaskingHelper.MaskSerial(input);
            Assert.Equal("ID-ANONIMO", masked);
        }
    }
}
