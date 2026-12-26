using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Tests
{
    public class TesseraFlyoutPresentHandoffPolicyTests
    {
        [Theory]
        [InlineData(false, false, false, "vol", "locks", "Meter", "Meter", false)]
        [InlineData(true, false, true, "locks", "vol", "Meter", "Meter", true)]
        [InlineData(true, true, false, "vol", "locks", "Meter", "Meter", true)]
        [InlineData(true, false, false, "locks", "vol", "Meter", "Meter", true)]
        [InlineData(true, false, false, "vol", "vol", "Meter", "Meter", false)]
        [InlineData(true, false, false, "vol", "vol", "Meter", "Fluent", true)]
        [InlineData(true, true, true, "vol", "vol", "Meter", "Meter", false)]
        public void Must_invalidate_pending_work_on_session_change(
            bool hasOpen,
            bool openStacked,
            bool nextStacked,
            string openKind,
            string nextKind,
            string openStyle,
            string nextStyle,
            bool expected)
        {
            _ = TesseraFlyoutPresentHandoffPolicy.MustInvalidatePendingWork(
                    hasOpen, openStacked, nextStacked, openKind, nextKind, openStyle, nextStyle)
                .Should().Be(expected);
        }

        [Fact]
        public void Status_kind_does_not_inherit_stacked_acrylic_eligibility()
        {
            Dictionary<string, string> stripOn = new() { ["showMediaStrip"] = "1", ["acrylic"] = "1" };
            _ = TesseraFlyoutMaterialFactory
                .NativeTranslucencyEligibleFromPayload(stripOn, "FluentTopSplit", kind: "locks")
                .Should().Be(TesseraNativeTranslucencyPolicy.IsEligibleFromPayload(stripOn, "FluentTopSplit"));
        }
    }
}
