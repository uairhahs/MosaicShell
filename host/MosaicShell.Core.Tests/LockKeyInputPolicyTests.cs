using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public class LockKeyInputPolicyTests
    {
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(unchecked((short)0x8001), true)]
        [InlineData(unchecked((short)0x8000), false)]
        public void IsToggleBitOn_reads_low_bit(short state, bool expected)
        {
            _ = LockKeyInputPolicy.IsToggleBitOn(state).Should().Be(expected);
        }
    }
}
