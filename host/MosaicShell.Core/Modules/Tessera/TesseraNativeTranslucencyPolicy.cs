using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// When Tessera flyouts get the OS blur behind them. On by default through hub <c>UseNativeTranslucency</c> (when
    /// signed off), with Skia frost where the system has no blur; before sign-off only through
    /// <see cref="HostLaunchOptions.TesseraNativeTranslucencyTrialFlag"/>.
    /// Stacked volume and media use one flyout window each under H3; see TesseraNativeTranslucencyStackedPolicy.
    /// Windows 11 is the supported evaluation and ship target. Windows 10 may pass the
    /// technical gate below but is best-effort only; MosaicShell makes no Win10 acrylic promises.
    /// </summary>
    public static class TesseraNativeTranslucencyPolicy
    {
        /// <summary>Compile kill-switch. Hotfix can set false without removing the flag parser.</summary>
        public const bool Available = true;

        /// <summary>Fluent / Windows11 kit corner radius; process-wide when trial is on.</summary>
        public const float SpikeCornerRadius = 12f;

        /// <summary>
        /// Technical floor for WinUIComposition acrylic (Windows 10 build 17134+).
        /// Passing this gate does not imply Win10 support; see class summary.
        /// </summary>
        public static bool OsSupportsWinUiAcrylic =>
            OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134);

        public static bool IsStackedMultiPanel(IReadOnlyDictionary<string, string>? payload)
        {
            return payload is not null && payload.TryGetValue("showMediaStrip", out string? raw) && raw is "1" or "true" or "True" or "on" or "On";
        }

        public static bool IsEligible(
            IReadOnlyDictionary<string, string>? payload,
            bool trialRequested,
            bool platformSupported,
            bool compileAvailable = Available,
            bool nativeTranslucencyRenderingAvailable = true,
            string? styleId = null)
        {
            // A style whose spec calls for matte-only chrome (MaterialYou, PlainText) must never
            // be eligible for any window-level transparency, Native Translucency included: the unpainted
            // window area around its shape has no local background to fall back on if the OS
            // composite silently fails, unlike every other style.
            return !TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).RequiresMatteChrome
                && compileAvailable && trialRequested && platformSupported && nativeTranslucencyRenderingAvailable && (!IsStackedMultiPanel(payload)
                || styleId is null
                || !TesseraStackedPlacementPolicy.SupportsStackedNativeTranslucency(styleId)) && TesseraFlyoutMaterialFactory.UseAcrylicFromPayload(payload);
        }

        /// <summary>
        /// After the platform's eval sign-off, persisted hub <c>UseNativeTranslucency</c> alone decides.
        /// Before sign-off, only the launch flag applies (as Windows did during its H2 eval).
        /// </summary>
        public static bool ResolveTrialRequested(bool launchFlag, bool persistedUseNativeTranslucency, bool evalComplete)
        {
            return Available && (evalComplete
                    ? persistedUseNativeTranslucency
                    : launchFlag);
        }

        /// <summary>Effective trial opt-in for this process (CLI flag or saved Tessera setting).</summary>
        public static bool IsTrialRequested()
        {
            TesseraSettings settings = TesseraFlyoutRequestBuilder.LoadSettings();
            return ResolveTrialRequested(
                HostLaunchOptions.TesseraNativeTranslucencyTrial,
                WantsOsBlur(settings.UseNativeTranslucency, settings.UseAcrylicBackdrop, NativeTranslucencyPlatform.Backend),
                TesseraNativeTranslucencySignOffPolicy.EvalCompleteForThisPlatform);
        }

        /// <summary>
        /// Whether the saved material wants the OS blur behind the card: Solid never, Native Translucency always, and
        /// Frosted wherever there is a blur (KWin, Windows), since the frosted glass is painted over it. Without one
        /// Frosted keeps the app's own frost.
        /// </summary>
        public static bool WantsOsBlur(bool useNativeTranslucency, bool useAcrylicBackdrop, NativeTranslucencyBackend backend)
        {
            return useAcrylicBackdrop
                && (useNativeTranslucency || NativeTranslucencyAcrylicSpec.AppPaintsAcrylicLayers(backend));
        }

        /// <summary>
        /// Whether a change of material needs MosaicShell restarted: on Windows the rounded blur's corner radius is a
        /// process-wide option read at start, so only a change in whether the OS blur is wanted needs one. Frosted to
        /// Native and back keep the blur. Elsewhere the material applies at the next flyout.
        /// </summary>
        public static bool MaterialChangeNeedsRestart(
            bool isWindows,
            bool wasNative,
            bool wasGlass,
            bool isNative,
            bool isGlass,
            NativeTranslucencyBackend backend)
        {
            return isWindows && WantsOsBlur(wasNative, wasGlass, backend) != WantsOsBlur(isNative, isGlass, backend);
        }

        public static bool IsEligibleFromPayload(
            IReadOnlyDictionary<string, string>? payload,
            string? styleId = null)
        {
            return IsEligible(
                payload,
                IsTrialRequested(),
                NativeTranslucencyPlatform.IsAvailable,
                nativeTranslucencyRenderingAvailable: !HostLaunchOptions.TesseraForceSoftwareRender,
                styleId: styleId);
        }
    }
}
