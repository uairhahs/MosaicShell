using MosaicShell.Core.Capabilities.Platform;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// H3: one flyout window per panel for stacked Tessera shells under the native translucency trial.
    /// Single-shell acrylic stays on <see cref="TesseraNativeTranslucencyPolicy"/>; this policy
    /// covers the volume and media strip, and the CoreUI multi-tile split behind its kill switch.
    /// </summary>
    public enum TesseraStackedPanelRole
    {
        Volume,
        Media,
        /// <summary>CoreUI device tile, behind <see cref="TesseraNativeTranslucencyStackedPolicy.CoreUiMultiWindowEnabled"/>.</summary>
        Device,
    }

    public static class TesseraNativeTranslucencyStackedPolicy
    {
        /// <summary>CoreUI N-window fork ships after volume+media strip is signed off.</summary>
        public const bool CoreUiMultiWindowEnabled = false;

        public const string VolumeSlotSuffix = FlyoutKinds.Volume;
        public const string MediaSlotSuffix = FlyoutKinds.Media;
        public const string DeviceSlotSuffix = "device";

        /// <summary>
        /// Win32 region clip radius for stacked native translucency HWNDs. Caps design radius (owned by
        /// the profile, ADR-0001) at half the shorter client edge so capsules (GNOME pill, Meter
        /// spine) do not leak square corners.
        /// </summary>
        public static float ResolvePanelCornerRadiusDip(
            string? styleId,
            TesseraStackedPanelRole role,
            double widthDip,
            double heightDip)
        {
            float cap = (float)Math.Min(Math.Max(1, widthDip), Math.Max(1, heightDip)) / 2f;
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            float design = role == TesseraStackedPanelRole.Volume
                ? profile.VolumeCornerRadiusDip
                : profile.MediaCornerRadiusDip;

            return Math.Min(design, cap);
        }

        public static bool IsVolumeMediaStripStacked(IReadOnlyDictionary<string, string>? payload)
        {
            return TesseraNativeTranslucencyPolicy.IsStackedMultiPanel(payload);
        }

        /// <summary>
        /// Is this style the CoreUI multi-tile style, owned by the profile (ADR-0001)? Gated
        /// behind the <see cref="CoreUiMultiWindowEnabled"/> kill switch, a global ship gate rather than a
        /// per-style fact, so it stays here. The analyzer calls styleId unused only while that constant is false.
        /// </summary>
#pragma warning disable IDE0060
        public static bool IsCoreUiMultiTile(string? styleId)
#pragma warning restore IDE0060
        {
            return CoreUiMultiWindowEnabled
                && TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).SupportsCoreUiMultiTile;
        }

        /// <summary>
        /// True when Host should present one flyout window per panel instead of one frost shell.
        /// Mutually exclusive with <see cref="TesseraNativeTranslucencyPolicy.IsEligible"/>.
        /// </summary>
        public static bool UseMultiWindowFromPayload(
            IReadOnlyDictionary<string, string>? payload,
            string? styleId = null,
            string? kind = null)
        {
            return UseMultiWindow(
                payload,
                styleId,
                trialRequested: TesseraNativeTranslucencyPolicy.IsTrialRequested(),
                platformSupported: NativeTranslucencyPlatform.IsAvailable,
                nativeTranslucencyRenderingAvailable: !HostLaunchOptions.TesseraForceSoftwareRender,
                kind: kind);
        }

        public static bool UseMultiWindow(
            IReadOnlyDictionary<string, string>? payload,
            string? styleId,
            bool trialRequested,
            bool platformSupported,
            bool nativeTranslucencyRenderingAvailable = true,
            string? kind = null)
        {
            return !TesseraStatusFlyoutPolicy.MustUseDedicatedSingleWindow(kind)
                && trialRequested && platformSupported && nativeTranslucencyRenderingAvailable
                && TesseraFlyoutMaterialFactory.UseAcrylicFromPayload(payload)
                && IsVolumeMediaStripStacked(payload)
                && TesseraStackedPlacementPolicy.SupportsStackedNativeTranslucency(styleId);
        }

        /// <summary>Logical panels for volume+media strip (phase 1).</summary>
        public static IReadOnlyList<TesseraStackedPanelRole> ResolveVolumeMediaPanels()
        {
            return [TesseraStackedPanelRole.Volume, TesseraStackedPanelRole.Media];
        }

        /// <summary>Logical panels for CoreUI (phase 2).</summary>
        public static IReadOnlyList<TesseraStackedPanelRole> ResolveCoreUiPanels()
        {
            return [TesseraStackedPanelRole.Device, TesseraStackedPanelRole.Volume, TesseraStackedPanelRole.Media];
        }

        public static IReadOnlyList<TesseraStackedPanelRole> ResolvePanels(
            IReadOnlyDictionary<string, string>? payload,
            string? styleId)
        {
            return IsCoreUiMultiTile(styleId)
                ? ResolveCoreUiPanels()
                : IsVolumeMediaStripStacked(payload) ? ResolveVolumeMediaPanels() : [];
        }

        public static string SlotSuffix(TesseraStackedPanelRole role)
        {
            return role switch
            {
                TesseraStackedPanelRole.Volume => VolumeSlotSuffix,
                TesseraStackedPanelRole.Media => MediaSlotSuffix,
                TesseraStackedPanelRole.Device => DeviceSlotSuffix,
                _ => throw new ArgumentOutOfRangeException(nameof(role)),
            };
        }

        /// <summary>Host flyout dictionary key: <c>Tessera:vol</c>, <c>Tessera:media</c>, …</summary>
        public static string WindowSlotKey(string moduleId, TesseraStackedPanelRole role)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            return $"{moduleId}:{SlotSuffix(role)}";
        }

        /// <summary>
        /// Per-HWND <c>TransientDismissed</c> key. Stacked slots must notify with the dictionary
        /// slot key so cascade matches live keys; CapsLock still notifies as <c>Tessera</c>.
        /// </summary>
        public static string ResolveTransientDismissNotifyKey(
            string moduleId,
            TesseraStackedPanelRole? role)
        {
            return role is { } r ? WindowSlotKey(moduleId, r) : moduleId;
        }

        /// <summary>
        /// Presenter consumers (capability sessions) subscribe by canonical module id.
        /// Strip a stacked slot suffix so <c>Tessera:vol</c> still notifies Tessera.
        /// </summary>
        public static string ResolveTransientDismissConsumerKey(string notifyKey)
        {
            if (string.IsNullOrWhiteSpace(notifyKey))
            {
                return notifyKey;
            }

            ReadOnlySpan<string> suffixes = [VolumeSlotSuffix, MediaSlotSuffix, DeviceSlotSuffix];
            for (int i = 0; i < suffixes.Length; i++)
            {
                string tail = ":" + suffixes[i];
                if (notifyKey.EndsWith(tail, StringComparison.OrdinalIgnoreCase))
                {
                    return notifyKey[..^tail.Length];
                }
            }

            return notifyKey;
        }

        /// <summary>
        /// Win32 Z-order rank (higher = closer to user). The focus dim is below all flyout slots.
        /// Volume is topmost so the slider thumb wins overlapping edge cases.
        /// </summary>
        public static int ZOrderRank(TesseraStackedPanelRole role)
        {
            return role switch
            {
                TesseraStackedPanelRole.Media => 1,
                TesseraStackedPanelRole.Device => 1,
                TesseraStackedPanelRole.Volume => 2,
                _ => 0,
            };
        }

        /// <summary>
        /// Cascade only when the notifying key is a live stacked slot. A superseded single-shell
        /// status dismiss (<c>Tessera</c>) must not hide volume/media.
        /// </summary>
        public static bool ShouldCascadeTransientDismissToStackedSession(
            string? dismissedKey,
            IReadOnlyList<string> liveSlotKeys)
        {
            if (string.IsNullOrWhiteSpace(dismissedKey)
                || liveSlotKeys.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < liveSlotKeys.Count; i++)
            {
                if (string.Equals(liveSlotKeys[i], dismissedKey, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Meter volume spine is 28 DIP. Stacked cluster relayout must not use the 40 DIP
        /// single-flyout width gate or the volume HWND never receives cluster placement.
        /// </summary>
        public const double ClusterRelayoutMinWidthDip = 1;
    }
}
