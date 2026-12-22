using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Capabilities.Platform
{
    public enum FlyoutScenarioStepKind
    {
        Show,
        Update,
        SoftRefresh,
        Hide,

        /// <summary>Start leaving as the auto-dismiss timer would, whatever the pointer is over.</summary>
        Dismiss,

        /// <summary>Wait until the flyout is effectively showing.</summary>
        WaitShown,

        /// <summary>Wait until the session reaches <see cref="FlyoutScenarioStep.Phase"/>.</summary>
        WaitPhase,

        /// <summary>Wait until nothing is showing.</summary>
        WaitHidden,

        /// <summary>
        /// Wait until the presenter's own trace has recorded one more line starting with
        /// <see cref="FlyoutScenarioStep.TracePrefix"/> than earlier waits on it needed. For the moments
        /// no public state shows, such as the exit motion having begun or ended.
        /// </summary>
        WaitTrace,
    }

    /// <summary>One scripted action. Waits name a state to reach, never a time to pass.</summary>
    public sealed record FlyoutScenarioStep(
        FlyoutScenarioStepKind Kind,
        FlyoutRequest? Request = null,
        TesseraFlyoutPhase? Phase = null,
        string? TracePrefix = null)
    {
        public static FlyoutScenarioStep Show(FlyoutRequest request)
        {
            return new(FlyoutScenarioStepKind.Show, request);
        }

        public static FlyoutScenarioStep Update(FlyoutRequest request)
        {
            return new(FlyoutScenarioStepKind.Update, request);
        }

        public static FlyoutScenarioStep Hide()
        {
            return new(FlyoutScenarioStepKind.Hide);
        }

        public static FlyoutScenarioStep Dismiss()
        {
            return new(FlyoutScenarioStepKind.Dismiss);
        }

        public static FlyoutScenarioStep WaitPhase(TesseraFlyoutPhase phase)
        {
            return new(FlyoutScenarioStepKind.WaitPhase, Phase: phase);
        }

        public static FlyoutScenarioStep WaitHidden()
        {
            return new(FlyoutScenarioStepKind.WaitHidden);
        }

        public static FlyoutScenarioStep WaitTrace(string tracePrefix)
        {
            return new(FlyoutScenarioStepKind.WaitTrace, TracePrefix: tracePrefix);
        }
    }

    /// <summary>A named, scripted sequence of presenter calls: the fixed input of a flyout baseline.</summary>
    public sealed record FlyoutScenario(string Name, IReadOnlyList<FlyoutScenarioStep> Steps);

    /// <summary>
    /// The scenarios of the flyout baseline (audit task A5): skips, a volume scrub, caps presses, and the
    /// overlaps where one action lands in the middle of another's motion. Requests carry the same payload
    /// keys the Tessera request builder produces.
    /// </summary>
    public static class FlyoutScenarios
    {
        /// <summary>Long enough that no scenario is cut short by the flyout dismissing itself.</summary>
        private const int NoAutoDismissMs = 60_000;

        /// <summary>Trace lines the presenter writes when a motion finishes and when a new one replaces it.</summary>
        private const string EntranceEnded = "motion complete entrance=True";

        private const string ExitSuperseded = "motion superseded entrance=False";

        /// <summary>
        /// The first live refresh after a present put the media session's own title in. It comes on a timer, so a scenario
        /// that could end around then waits for it, or its marquee count would vary.
        /// </summary>
        private const string TitleRefreshed = "marquee restart n=2 ";

        private const string ExitEnded = "motion complete entrance=False";

        /// <summary>
        /// The flyout dismisses itself this soon after it is shown, which starts the exit motion while the entrance
        /// is still running. For a later dismissal use <see cref="FlyoutScenarioStep.Dismiss"/>: the dismiss timer is
        /// skipped while the pointer is over the window, and the headless pointer sits over it once it has settled.
        /// </summary>
        private const int EarlyDismissMs = 30;

        private static readonly string[] ShortTitles = ["Humid", "Flamingo", "Midnight City"];

        private static readonly string[] LongTitles =
        [
            new string('A', 280) + " (Extended Mix)",
            new string('B', 300) + " (Live at the Opera House)",
            new string('C', 270) + " (Remastered)",
        ];

        public static IReadOnlyList<FlyoutScenario> All(string styleId)
        {
            return
            [
                new("skip-x3-short-titles", Skips(styleId, ShortTitles)),
                new("skip-x3-long-titles", Skips(styleId, LongTitles)),
                new("volume-scrub", VolumeScrub(styleId)),
                new("caps-x5", CapsPresses(styleId)),
                new("dismiss-then-skip",
                [
                    FlyoutScenarioStep.Show(Media(styleId, "Humid", EarlyDismissMs)),
                    FlyoutScenarioStep.WaitTrace(ExitEnded),
                    FlyoutScenarioStep.WaitHidden(),
                    FlyoutScenarioStep.Show(Media(styleId, "Flamingo")),
                    FlyoutScenarioStep.WaitPhase(TesseraFlyoutPhase.Shown),
                    FlyoutScenarioStep.Hide(),
                    FlyoutScenarioStep.WaitHidden(),
                ]),
                new("skip-during-exit",
                [
                    // Dismissed once fully open and changed in the same breath, so the exit has begun and cannot have ended.
                    FlyoutScenarioStep.Show(Media(styleId, "Humid")),
                    FlyoutScenarioStep.WaitTrace(EntranceEnded),
                    FlyoutScenarioStep.WaitTrace(TitleRefreshed),
                    FlyoutScenarioStep.Dismiss(),
                    FlyoutScenarioStep.Show(Media(styleId, "Flamingo")),
                    FlyoutScenarioStep.WaitTrace(ExitSuperseded),
                    FlyoutScenarioStep.WaitTrace(TitleRefreshed),
                    FlyoutScenarioStep.WaitPhase(TesseraFlyoutPhase.Shown),
                    FlyoutScenarioStep.Hide(),
                    FlyoutScenarioStep.WaitHidden(),
                ]),
                new("dismiss-during-entrance",
                [
                    FlyoutScenarioStep.Show(Media(styleId, "Humid", EarlyDismissMs)),
                    FlyoutScenarioStep.WaitTrace(ExitEnded),
                    FlyoutScenarioStep.WaitHidden(),
                    FlyoutScenarioStep.Hide(),
                    FlyoutScenarioStep.WaitHidden(),
                ]),
            ];
        }

        private static List<FlyoutScenarioStep> Skips(string styleId, string[] titles)
        {
            // The first track change presents the flyout; later ones arrive while it is shown and patch it.
            List<FlyoutScenarioStep> steps =
            [
                FlyoutScenarioStep.Show(Media(styleId, titles[0])),
                FlyoutScenarioStep.WaitPhase(TesseraFlyoutPhase.Shown),
            ];
            foreach (string title in titles.Skip(1))
            {
                steps.Add(FlyoutScenarioStep.Update(Media(styleId, title)));
            }

            steps.Add(FlyoutScenarioStep.Hide());
            steps.Add(FlyoutScenarioStep.WaitHidden());
            return steps;
        }

        private static List<FlyoutScenarioStep> VolumeScrub(string styleId)
        {
            List<FlyoutScenarioStep> steps =
            [
                FlyoutScenarioStep.Show(Volume(styleId, 10)),
                FlyoutScenarioStep.WaitPhase(TesseraFlyoutPhase.Shown),
            ];

            // A scrub is a burst of updates with nothing between them.
            foreach (int level in new[] { 15, 20, 25, 30, 35, 40, 45, 50 })
            {
                steps.Add(FlyoutScenarioStep.Update(Volume(styleId, level)));
            }

            steps.Add(FlyoutScenarioStep.Hide());
            steps.Add(FlyoutScenarioStep.WaitHidden());
            return steps;
        }

        private static List<FlyoutScenarioStep> CapsPresses(string styleId)
        {
            List<FlyoutScenarioStep> steps =
            [
                FlyoutScenarioStep.Show(Caps(styleId, on: true)),
                FlyoutScenarioStep.WaitPhase(TesseraFlyoutPhase.Shown),
            ];
            foreach (bool on in new[] { false, true, false, true })
            {
                steps.Add(FlyoutScenarioStep.Update(Caps(styleId, on)));
            }

            steps.Add(FlyoutScenarioStep.Hide());
            steps.Add(FlyoutScenarioStep.WaitHidden());
            return steps;
        }

        private static FlyoutRequest Media(string styleId, string title, int autoDismissMs = NoAutoDismissMs)
        {
            return Request(FlyoutKinds.Media, styleId, new Dictionary<string, string>
            {
                ["mediaTitle"] = title,
                ["mediaArtist"] = "Test Artist",
                ["mediaPlaying"] = "1",
                ["showMediaStrip"] = "1",
            }, autoDismissMs);
        }

        private static FlyoutRequest Volume(string styleId, int percent)
        {
            return Request(FlyoutKinds.Volume, styleId, new Dictionary<string, string>
            {
                ["volume"] = (percent / 100.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                ["muted"] = "0",
            });
        }

        private static FlyoutRequest Caps(string styleId, bool on)
        {
            return Request(FlyoutKinds.Locks, styleId, new Dictionary<string, string>
            {
                ["lock"] = "CapsLock",
                ["on"] = on ? "1" : "0",
            });
        }

        private static FlyoutRequest Request(string kind, string styleId, Dictionary<string, string> payload, int autoDismissMs = NoAutoDismissMs)
        {
            return new FlyoutRequest(ModuleIds.Tessera, kind, styleId, Payload: payload, AutoDismissMs: autoDismissMs);
        }
    }
}
