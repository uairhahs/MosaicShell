using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;

namespace MosaicShell.Host.Tests
{
    /// <summary>
    /// A change that lands while the flyout is fading out brings it back. From then on it is an ordinary open flyout:
    /// further changes patch it, and it leaves with its exit animation.
    /// </summary>
    public sealed class FlyoutInterruptedExitTests : HeadlessHostTest
    {
        public FlyoutInterruptedExitTests()
            : base(HostLaunchOptions.TesseraForceSoftwareRenderFlag)
        {
        }

        private static FlyoutRequest Media(string title)
        {
            return new FlyoutRequest(
                ModuleIds.Tessera,
                FlyoutKinds.Media,
                "Fluent",
                Payload: new Dictionary<string, string>
                {
                    ["mediaTitle"] = title,
                    ["mediaArtist"] = "Test Artist",
                    ["mediaPlaying"] = "1",
                    ["showMediaStrip"] = "1",
                },
                AutoDismissMs: 60_000);
        }

        /// <summary>
        /// Shows a flyout, and once it is fully there makes it leave and changes it in the same breath: the exit has begun and
        /// cannot have ended, however slow the machine.
        /// </summary>
        private static List<FlyoutScenarioStep> InterruptedExit()
        {
            return
            [
                FlyoutScenarioStep.Show(Media("Humid")),
                FlyoutScenarioStep.WaitTrace("motion complete entrance=True"),
                FlyoutScenarioStep.Dismiss(),
                FlyoutScenarioStep.Show(Media("Flamingo")),
                FlyoutScenarioStep.WaitTrace("motion superseded entrance=False"),
            ];
        }

        [AvaloniaFact]
        public void A_change_after_an_interrupted_exit_patches_the_flyout()
        {
            FlyoutTraceSummary summary = FlyoutScenarioDriver.Run(new FlyoutScenario("change-after-interrupted-exit",
            [
                .. InterruptedExit(),
                FlyoutScenarioStep.Show(Media("Midnight City")),
                FlyoutScenarioStep.WaitTrace("ingress decision=PatchActiveSession"),
                FlyoutScenarioStep.Hide(),
                FlyoutScenarioStep.WaitHidden(),
            ]));

            _ = summary.ToGolden().Should().Contain("decisions: ColdBuild,RebuildInPlace,PatchActiveSession\n");
        }

        [AvaloniaFact]
        public void A_flyout_brought_back_during_its_exit_still_leaves_with_the_exit_animation()
        {
            FlyoutTraceSummary summary = FlyoutScenarioDriver.Run(new FlyoutScenario("dismiss-after-interrupted-exit",
            [
                .. InterruptedExit(),
                FlyoutScenarioStep.Dismiss(),
                FlyoutScenarioStep.WaitTrace("motion complete entrance=False"),
                FlyoutScenarioStep.WaitHidden(),
            ]));

            _ = summary.ToGolden().Should().Contain("motion: enter,exit,exit\n");
        }
    }
}
