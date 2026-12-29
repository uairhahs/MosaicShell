using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Capabilities.BuiltIn
{
    /// <summary>
    /// Tessera OSD replacement. Platform (<see cref="CapabilityFlyoutSession"/>,
    /// <see cref="MediaSessionPlatform"/>) owns flyout routing and media signals;
    /// this module builds requests and wires Tessera-specific hooks/settings.
    /// </summary>
    public sealed class TesseraCapability(ICapabilityContext context) : IModuleCapability
    {
        private readonly ICapabilityContext _ctx = context;
        private readonly TesseraFlyoutRequestBuilder _requests = new();
        private TesseraSettings _settings = new();
        private DateTime _settingsMtimeUtc = DateTime.MinValue;
        private long _settingsLength = -1;
        private string? _settingsText;
        private DateTime _settingsCheckedUtc = DateTime.MinValue;

        // A write time this close to the last read may hide a second save in the same clock tick
        // (Windows ~16 ms, FAT 2 s), so the stamp alone is not trusted inside this window.
        private static readonly TimeSpan RacySettingsWindow = TimeSpan.FromSeconds(2);
        private LockKeyState? _lastLock;
        private bool _presentingMedia;
        private bool _mediaAcquired;

        public string ModuleId => "Tessera";
        public bool IsArmed { get; private set; }

        private HostServices Services => _ctx.Services;
        private CapabilityFlyoutSession Flyouts => _ctx.Flyouts;

        public Task ArmAsync(CancellationToken cancellationToken = default)
        {
            if (IsArmed)
            {
                return Task.CompletedTask;
            }

            ReloadSettings();
            Services.Audio.Changed += OnVolume;
            Services.BrightnessChanges.Changed += OnBrightness;
            Services.BrightnessChanges.Start();
            Services.OsdSuppressor.Start();
            Services.ShellFlyoutTriggers.Triggered += OnShellTrigger;
            Services.ShellFlyoutTriggers.Start();
            if (_settings.UseLegacyVolumeHooks)
            {
                Services.LegacyVolumeKeys.Pressed += OnLegacyKey;
                StartLegacyVolumeHook();
            }
            if (_settings.EnableLockFlyouts)
            {
                Services.LockKeys.Changed += OnLock;
                StartLockKeysHook();
            }
            if (_settings.EnableFlightFlyouts)
            {
                Services.Airplane.Changed += OnFlight;
                Services.Airplane.Start();
            }

            if (_settings.EnableMediaFlyouts || _settings.ShowMediaStripOnVolume)
            {
                _ctx.Media.Acquire();
                _ctx.Media.Signal += OnMediaSignal;
                _mediaAcquired = true;
            }

            Flyouts.SetPresentSettleHandler(OnMediaPresentSettle);
            IsArmed = true;
            return Task.CompletedTask;
        }

        public Task DisarmAsync(CancellationToken cancellationToken = default)
        {
            if (!IsArmed)
            {
                return Task.CompletedTask;
            }

            Flyouts.SetPresentSettleHandler(null);
            if (_mediaAcquired)
            {
                _ctx.Media.Signal -= OnMediaSignal;
                _ctx.Media.Release();
                _mediaAcquired = false;
            }
            Services.Audio.Changed -= OnVolume;
            Services.BrightnessChanges.Changed -= OnBrightness;
            Services.BrightnessChanges.Stop();
            Services.OsdSuppressor.Stop();
            Services.ShellFlyoutTriggers.Triggered -= OnShellTrigger;
            Services.ShellFlyoutTriggers.Stop();
            Services.LegacyVolumeKeys.Pressed -= OnLegacyKey;
            StopLegacyVolumeHook();
            Services.LockKeys.Changed -= OnLock;
            StopLockKeysHook();
            Services.Airplane.Changed -= OnFlight;
            Services.Airplane.Stop();
            Flyouts.Hide();
            Flyouts.ClearMediaIdentity();
            IsArmed = false;
            return Task.CompletedTask;
        }

        private void OnShellTrigger(object? s, ShellFlyoutKind kind)
        {
            _ctx.Ui.RunOnHostThread(() =>
            {
                EnsureSettingsFresh();
                switch (kind)
                {
                    case ShellFlyoutKind.Volume:
                        RouteFlyout(FlyoutKinds.Volume, FlyoutSyncTrigger.Volume);
                        break;
                    case ShellFlyoutKind.Brightness:
                        RouteFlyout(FlyoutKinds.Brightness, FlyoutSyncTrigger.Brightness);
                        break;
                    case ShellFlyoutKind.Media:
                        if (_settings.EnableMediaFlyouts)
                        {
                            PresentMediaFlyout(pumpFirst: true, FlyoutSyncTrigger.ShellMedia);
                        }

                        break;
                    default:
                        break;
                }
            });
        }

        private void OnVolume(object? s, EventArgs e)
        {
            _ctx.Ui.RunOnHostThread(() => RouteFlyout(FlyoutKinds.Volume, FlyoutSyncTrigger.Volume));
        }

        private void OnBrightness(object? s, EventArgs e)
        {
            _ctx.Ui.RunOnHostThread(() => RouteFlyout(FlyoutKinds.Brightness, FlyoutSyncTrigger.Brightness));
        }

        private void OnMediaSignal(MediaSessionSignal signal)
        {
            _ctx.Ui.RunOnHostThread(() =>
            {
                EnsureSettingsFresh();
                if (signal.Kind == MediaSessionSignalKind.Progress)
                {
                    if (!Flyouts.IsVisible)
                    {
                        return;
                    }

                    if (!MediaFlyoutRouter.IsStripKind(Flyouts.OpenKind))
                    {
                        return;
                    }

                    Flyouts.SoftRefresh(BuildRequest(Flyouts.OpenKind, null));
                    return;
                }

                MediaSessionInfo? current = signal.Current;
                bool visible = Flyouts.IsVisible;
                MediaFlyoutAction action = MediaFlyoutRouter.Resolve(
                    _settings.EnableMediaFlyouts,
                    visible,
                    Flyouts.OpenKind);

                if (FlyoutTrace.IsEnabled)
                {
                    // Runs on every progress tick; skip building the line when nothing records it.
                    FlyoutTrace.Write(
                        $"media signal kind={signal.Kind} boundary={signal.IsTrackBoundary} "
                        + $"visible={visible} openKind={(string.IsNullOrEmpty(Flyouts.OpenKind) ? "-" : Flyouts.OpenKind)} "
                        + $"action={action} app={MediaSignalTraceText.Text(current?.AppId)} art={MediaSignalTraceText.Art(current?.ThumbnailPng)} "
                        + $"pos={current?.PositionSeconds ?? -1:0.#}/{current?.DurationSeconds ?? -1:0.#} "
                        + $"artist=[{MediaSignalTraceText.Text(current?.Artist)}] title=[{MediaSignalTraceText.Text(current?.Title)}]");
                    if (Services.Media is IMediaSourceDiagnostics sources)
                    {
                        FlyoutTrace.Write("media sources " + sources.DescribeSources());
                    }
                }

                if (action == MediaFlyoutAction.PresentMediaFlyout
                    && visible
                    && FlyoutKinds.Is(Flyouts.OpenKind, FlyoutKinds.Media)
                    && !signal.IsTrackBoundary)
                {
                    FlyoutTrace.Write("media signal -> SoftRefresh (non-boundary on visible media)");
                    Flyouts.SoftRefresh(BuildRequest(FlyoutKinds.Media, null));
                    return;
                }

                switch (action)
                {
                    case MediaFlyoutAction.SoftRefreshVisible:
                        Flyouts.SoftRefresh(BuildRequest(Flyouts.OpenKind, null));
                        break;
                    case MediaFlyoutAction.PresentMediaFlyout:
                        FlyoutSyncTrigger trigger = MediaKeyStandInPolicy.Trigger(
                            signal,
                            Services.Features.Has(HostPlatform.DesktopFeature.MediaKeys));
                        if (!Flyouts.ShouldColdPresentMedia(trigger, signal.IsTrackBoundary))
                        {
                            break;
                        }

                        PresentMediaFlyout(pumpFirst: false, trigger, signal.IsTrackBoundary);
                        break;
                    case MediaFlyoutAction.Ignore:
                        break;
                    default:
                        break;
                }
            });
        }

        private void OnLock(object? s, LockKeyState state)
        {
            EnsureSettingsFresh();
            if (!_settings.EnableLockFlyouts)
            {
                return;
            }

            _lastLock = state;
            Dictionary<string, string> payload = new()
            {
                ["lock"] = state.Key.ToString(),
                ["on"] = state.IsOn ? "1" : "0"
            };
            _ctx.Ui.RunOnHostThread(() => RouteFlyout(FlyoutKinds.Locks, FlyoutSyncTrigger.StatusToggle, payload));
        }

        private void OnFlight(object? s, EventArgs e)
        {
            EnsureSettingsFresh();
            if (!_settings.EnableFlightFlyouts || !Services.Airplane.IsSupported)
            {
                return;
            }

            Dictionary<string, string> payload = new()
            {
                ["on"] = Services.Airplane.IsEnabled ? "1" : "0"
            };
            _ctx.Ui.RunOnHostThread(() => RouteFlyout(FlyoutKinds.Flight, FlyoutSyncTrigger.StatusToggle, payload));
        }

        private void OnLegacyKey(object? s, LegacyVolumeKey key)
        {
            switch (key)
            {
                case LegacyVolumeKey.Up:
                    Services.Audio.MasterVolume = StepVolume(
                        Services.Audio.MasterVolume,
                        Math.Max(1, (int)Math.Round(_settings.LegacyVolumeStep * 100)));
                    break;
                case LegacyVolumeKey.Down:
                    Services.Audio.MasterVolume = StepVolume(
                        Services.Audio.MasterVolume,
                        -Math.Max(1, (int)Math.Round(_settings.LegacyVolumeStep * 100)));
                    break;
                case LegacyVolumeKey.Mute:
                    Services.Audio.IsMuted = !Services.Audio.IsMuted;
                    break;
                default:
                    break;
            }
            RouteFlyout(FlyoutKinds.Volume, FlyoutSyncTrigger.Volume);
        }

        private static double StepVolume(double current, int deltaPercent)
        {
            return VolumePercent.Step(current, deltaPercent);
        }

        private void PresentMediaFlyout(
            bool pumpFirst,
            FlyoutSyncTrigger trigger,
            bool isTrackBoundary = false)
        {
            if (!Flyouts.ShouldColdPresentMedia(trigger, isTrackBoundary))
            {
                return;
            }

            if (_presentingMedia)
            {
                RouteFlyout(FlyoutKinds.Media, trigger);
                return;
            }

            _presentingMedia = true;
            try
            {
                if (pumpFirst)
                {
                    _ctx.Media.PumpTimeline();
                }

                RouteFlyout(FlyoutKinds.Media, trigger);
            }
            finally
            {
                _presentingMedia = false;
            }
        }

        private void RouteFlyout(
            string kind,
            FlyoutSyncTrigger trigger,
            IReadOnlyDictionary<string, string>? payload = null)
        {
            try
            {
                EnsureSettingsFresh();
                try { Services.OsdSuppressor.SuppressBurst(3500); } catch { /* soft-fail */ }

                if (IsShownBySubstrate(kind))
                {
                    Flyouts.MarkSeen(Services.Media.Current);
                    Flyouts.Hide();
                    return;
                }

                FlyoutRequest request = BuildRequest(kind, payload);
                Flyouts.Route(
                    request,
                    trigger,
                    TesseraLook.LayoutFor(_settings),
                    Services.Media.Current);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TesseraCapability] {ex}");
            }
        }

        /// <summary>Substrate has the volume, the brightness and the player on screen while it is open.</summary>
        private bool IsShownBySubstrate(string kind)
        {
            return (FlyoutKinds.Is(kind, FlyoutKinds.Volume)
                    || FlyoutKinds.Is(kind, FlyoutKinds.Media)
                    || (FlyoutKinds.Is(kind, FlyoutKinds.Brightness) && Services.Brightness.IsSupported))
                && _ctx.Ui.HostUi.IsOverlayOpen(ModuleIds.Substrate);
        }

        /// <summary>
        /// The settle refresh after a media present. Its timer fires on a pool thread; the presenter's windows belong to
        /// the host thread, so the work goes there, as every other handler's does.
        /// </summary>
        private void OnMediaPresentSettle()
        {
            if (!IsArmed)
            {
                return;
            }

            _ctx.Ui.RunOnHostThread(RefreshAfterMediaSettle);
        }

        private void RefreshAfterMediaSettle()
        {
            if (!IsArmed)
            {
                return;
            }

            try
            {
                _ctx.Media.PumpTimeline();
                if (!FlyoutKinds.Is(Flyouts.OpenKind, FlyoutKinds.Media))
                {
                    return;
                }

                if (!Flyouts.IsVisible)
                {
                    if (!Flyouts.ShouldColdPresentMedia(FlyoutSyncTrigger.MediaSession))
                    {
                        return;
                    }

                    PresentMediaFlyout(pumpFirst: false, FlyoutSyncTrigger.MediaSession);
                    return;
                }

                Flyouts.SoftRefresh(BuildRequest(FlyoutKinds.Media, null));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TesseraCapability media settle] {ex}");
            }
        }

        private FlyoutRequest BuildRequest(string kind, IReadOnlyDictionary<string, string>? payload)
        {
            EnsureSettingsFresh();
            return _requests.Build(Services, _settings, kind, payload, _lastLock);
        }

        private void ReloadSettings()
        {
            string priorStyle = _settings.Style;
            string path = ModuleSettingsStore.PathFor("Tessera");
            // Snapshot before loading: a save racing the load then costs a reload, not a lost update.
            FileInfo info = new(path);
            _settingsMtimeUtc = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            _settingsLength = info.Exists ? info.Length : -1;
            _settingsText = TryReadSettingsText(path);
            _settingsCheckedUtc = DateTime.UtcNow;
            _settings = ModuleSettingsStore.Load("Tessera", () => new TesseraSettings());
            TryLog(
                $"settings reloaded: style {priorStyle} -> {_settings.Style}, "
                + $"autoDismissMs={_settings.AutoDismissMs}, mtimeUtc={_settingsMtimeUtc:O}");
        }

        private void EnsureSettingsFresh()
        {
            string path = ModuleSettingsStore.PathFor("Tessera");
            FileInfo info = new(path);
            DateTime mtime = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            long length = info.Exists ? info.Length : -1;
            if (mtime != _settingsMtimeUtc || length != _settingsLength)
            {
                ReloadSettings();
                return;
            }

            // Same stamp. Trust it once the file was read well after its write time; until then
            // compare contents, as git does for racily clean index entries.
            if (_settingsCheckedUtc - mtime >= RacySettingsWindow)
            {
                return;
            }

            string? text = TryReadSettingsText(path);
            if (text is null)
            {
                return; // Unreadable mid-write; the next event checks again.
            }

            if (text != _settingsText)
            {
                ReloadSettings();
                return;
            }

            _settingsCheckedUtc = DateTime.UtcNow;
        }

        private static string? TryReadSettingsText(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Traces Tessera settings reloads (e.g. after Hub Save) so it is visible whether
        /// and when an already-armed capability actually picks up a saved style change, rather
        /// than only the Hub-side confirmation that the settings file was written.</summary>
        private static void TryLog(string line)
        {
            DiagnosticLog.Append("flyout.log", $"[TesseraCapability] {line}");
        }

        private void StartLockKeysHook()
        {
            Services.LockKeys.Start();
        }

        private void StopLockKeysHook()
        {
            Services.LockKeys.Stop();
        }

        private void StartLegacyVolumeHook()
        {
            _ctx.Ui.RunOnHostThread(Services.LegacyVolumeKeys.Start);
        }

        private void StopLegacyVolumeHook()
        {
            _ctx.Ui.RunOnHostThread(Services.LegacyVolumeKeys.Stop);
        }

        public void Dispose()
        {
            DisarmAsync().GetAwaiter().GetResult();
        }
    }
}
