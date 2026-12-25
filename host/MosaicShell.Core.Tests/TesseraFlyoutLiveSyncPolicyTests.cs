using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Tests
{
    public class TesseraFlyoutLiveSyncPolicyTests
    {
        [Fact]
        public void Soft_frost_opacity_zero_is_not_effectively_showing()
        {
            _ = TesseraFlyoutLiveSyncPolicy.IsEffectivelyShowing(windowVisible: true, opacity: 0).Should().BeFalse();
            _ = TesseraFlyoutLiveSyncPolicy.IsEffectivelyShowing(windowVisible: true, opacity: 1).Should().BeTrue();
            _ = TesseraFlyoutLiveSyncPolicy.IsEffectivelyShowing(windowVisible: false, opacity: 1).Should().BeFalse();
        }

        [Fact]
        public void Tessera_content_requires_live_host_for_successful_session()
        {
            _ = TesseraFlyoutLiveSyncPolicy.IsSuccessfulTesseraContent(hasLiveHost: true, isFallbackContent: false)
                .Should().BeTrue();
            _ = TesseraFlyoutLiveSyncPolicy.IsSuccessfulTesseraContent(hasLiveHost: false, isFallbackContent: false)
                .Should().BeFalse();
            _ = TesseraFlyoutLiveSyncPolicy.IsSuccessfulTesseraContent(hasLiveHost: true, isFallbackContent: true)
                .Should().BeFalse();
        }

        [Fact]
        public void Coalesce_reports_retry_after_when_throttled()
        {
            TesseraFlyoutLiveSyncCoalescer gate = new(TimeSpan.FromMilliseconds(100));
            TimeSpan t0 = TimeSpan.FromSeconds(5);
            _ = gate.TryBeginFlush(t0, out _).Should().BeTrue();
            _ = gate.TryBeginFlush(t0 + TimeSpan.FromMilliseconds(40), out TimeSpan retry).Should().BeFalse();
            _ = retry.Should().Be(TimeSpan.FromMilliseconds(60));
        }

        [Fact]
        public void Update_dispatch_gate_merges_same_frame_burst_into_one_post()
        {
            TesseraFlyoutUpdateDispatchGate gate = new();
            int posts = 0;
            for (int i = 0; i < 50; i++)
            {
                if (gate.TryEnqueue() == TesseraFlyoutUpdateDispatchKind.PostNow)
                {
                    posts++;
                }
            }

            _ = posts.Should().Be(1);
            _ = gate.HasScheduledDispatch.Should().BeTrue();
            gate.CompleteDispatch();
            _ = gate.TryEnqueue().Should().Be(TesseraFlyoutUpdateDispatchKind.PostNow);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void ApplyRequest_replays_show_and_zeros_the_surface_only_on_hidden_revive(
            bool reuseWasVisible,
            bool revives)
        {
            _ = TesseraFlyoutLiveSyncPolicy.ShouldPlayShowAnimationAfterApplyRequest(reuseWasVisible).Should().Be(revives);
            _ = TesseraFlyoutLiveSyncPolicy.ShouldZeroMotionSurfaceOnApplyRequest(reuseWasVisible).Should().Be(revives);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void Visible_rebuild_snaps_reveal_to_rest(bool reuseWasVisible, bool snapRest)
        {
            _ = TesseraFlyoutLiveSyncPolicy
                .ShouldSnapRevealToRestAfterApplyRequest(reuseWasVisible)
                .Should().Be(snapRest);
        }
    }
}
