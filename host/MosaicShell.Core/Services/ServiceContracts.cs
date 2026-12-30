namespace MosaicShell.Core.Services
{
    public interface IAudioService : IDisposable
    {
        double MasterVolume { get; set; }
        bool IsMuted { get; set; }

        /// <summary>Something else changed the volume or the mute.</summary>
        event EventHandler? Changed;

        /// <summary>
        /// MosaicShell set the volume, with a slider or by answering the volume keys. Not a <see cref="Changed"/>, which
        /// brings up Tessera's flyout; whatever shows the volume listens to both.
        /// </summary>
        event EventHandler? Adjusted;
    }

    /// <summary>An app that plays sound.</summary>
    /// <param name="Id">Names it to <see cref="IAppAudioService"/>.</param>
    /// <param name="DisplayName">Its name for the user.</param>
    /// <param name="Volume">From 0 to 1.</param>
    /// <param name="IsMuted">Whether it is muted.</param>
    /// <param name="IconSource">What <see cref="IAppIcons"/> finds its icon by, when the system says.</param>
    public sealed record AppAudioSession(string Id, string DisplayName, double Volume, bool IsMuted, string? IconSource = null);

    public interface IAppAudioService : IDisposable
    {
        IReadOnlyList<AppAudioSession> GetSessions();
        void SetVolume(string sessionId, double volume);
        void SetMuted(string sessionId, bool muted);
        event EventHandler? SessionsChanged;
    }

    public interface IBrightnessService
    {
        bool IsSupported { get; }
        double Brightness { get; set; }
    }

    /// <summary>The media session a flyout shows: what is playing, where it is, and what can be done to it.</summary>
    /// <param name="Title">The track title, when the player gives one.</param>
    /// <param name="Artist">The artist, when the player gives one.</param>
    /// <param name="AppId">The app playing it, as the OS names it.</param>
    /// <param name="IsPlaying">Playing, not paused or stopped.</param>
    /// <param name="ThumbnailPng">The cover as PNG bytes, when there is one.</param>
    /// <param name="PositionSeconds">Where playback is, in seconds.</param>
    /// <param name="DurationSeconds">The track's length in seconds; 0 when unknown.</param>
    /// <param name="LikeRating">Browser like rating when known (0 unrated, 1 disliked, 5 liked); null for native SMTC-only.</param>
    /// <param name="Capabilities">What the browser player behind this session can be asked to do; none for native SMTC-only.</param>
    public sealed record MediaSessionInfo(
        string? Title,
        string? Artist,
        string? AppId,
        bool IsPlaying,
        byte[]? ThumbnailPng = null,
        double PositionSeconds = 0,
        double DurationSeconds = 0,
        int? LikeRating = null,
        BrowserMediaCapabilities Capabilities = BrowserMediaCapabilities.None);

    public interface IMediaSessionService : IDisposable
    {
        MediaSessionInfo? Current { get; }
        /// <summary>Title / artist / play-state / thumbnail identity changes.</summary>
        event EventHandler? Changed;
        /// <summary>Timeline position ticks while playing: refresh visible UI only; do not open flyouts.</summary>
        event EventHandler? ProgressChanged;
        /// <summary>
        /// Poll SMTC timeline (and retry thumbnail if missing). Safe to call from a UI timer -
        /// many players (YouTube Music) do not raise TimelinePropertiesChanged.
        /// </summary>
        void PumpTimeline();
        Task PlayPauseAsync();
        Task NextAsync();
        Task PreviousAsync();
        Task SeekAsync(double positionSeconds);
        Task ToggleShuffleAsync();
        Task ToggleRepeatAsync();
        /// <summary>Like or remove like (never thumbs-down). <paramref name="wantLiked"/> comes from UI heart state.</summary>
        Task ToggleLikeAsync(bool wantLiked);
        /// <summary>Dislike or clear dislike (YouTube Music / like-dislike players only).</summary>
        Task ToggleDislikeAsync(bool wantDisliked);

        /// <summary>Brings the app that is playing to the front; nothing when it cannot be found.</summary>
        Task OpenAppAsync();
    }

    /// <summary>
    /// Implemented by a media service that merges several sources, so a diagnostic can say which one
    /// supplied each field instead of showing only the merged result.
    /// </summary>
    public interface IMediaSourceDiagnostics
    {
        string DescribeSources();
    }

    public interface IHotkeyService : IDisposable
    {
        bool Register(string id, ModifierKeys modifiers, int virtualKey, Action callback);
        void Unregister(string id);

        /// <summary>Shortcuts of the system's own that this can take. The system keeps them from a window that waits for one.</summary>
        IReadOnlyList<string> TakesFromSystem => [];
    }

    [Flags]
    public enum ModifierKeys
    {
        None = 0,
        Alt = 1,
        Control = 2,
        Shift = 4,
        Win = 8,
    }

    public sealed record DiskMetric(string Name, double FreeGb, double TotalGb);
    public sealed record SystemMetricsSnapshot(
        double CpuPercent,
        double RamUsedPercent,
        double RamUsedGb,
        double RamTotalGb,
        IReadOnlyList<DiskMetric> Disks,
        string MachineName);

    public interface ISystemMetricsService : IDisposable
    {
        SystemMetricsSnapshot Sample();
    }

    public interface IAudioLevelService : IDisposable
    {
        /// <summary>Samples per second of <see cref="CopyLatest"/>.</summary>
        int SampleRate { get; }

        /// <summary>The newest sound of the default output, mixed to mono, oldest first; at most <see cref="AudioSpectrum.Size"/> samples, zero in silence.</summary>
        void CopyLatest(Span<float> mono);

        /// <summary>Records from now until <see cref="Stop"/>; nothing records before.</summary>
        void Start();
        void Stop();
    }

    public interface IAutostartService
    {
        bool IsEnabled { get; }

        /// <summary>
        /// Starts MosaicShell at sign-in, or stops doing so. <paramref name="inTray"/> starts it with the Hub window
        /// closed (<see cref="Settings.HubSettings.StartInTray"/>).
        /// </summary>
        void SetEnabled(bool enabled, bool inTray);
    }

    /// <summary>Composition root for OS services used by tiles and hub.</summary>
    public sealed class HostServices : IDisposable
    {
        public required IAudioService Audio { get; init; }
        public required IAppAudioService AppAudio { get; init; }
        public required IBrightnessService Brightness { get; init; }
        public required IMediaSessionService Media { get; init; }
        public required IHotkeyService Hotkeys { get; init; }
        public required ISystemMetricsService Metrics { get; init; }
        public required IAudioLevelService AudioLevels { get; init; }
        public required IAutostartService Autostart { get; init; }
        public required IBrightnessChangeSource BrightnessChanges { get; init; }
        public required INativeOsdSuppressor OsdSuppressor { get; init; }
        public required ILegacyMediaKeyHook LegacyVolumeKeys { get; init; }
        public required IIdleService Idle { get; init; }
        public required IFullscreenProbe Fullscreen { get; init; }
        public required ILockKeysService LockKeys { get; init; }
        public required IAirplaneModeService Airplane { get; init; }
        public required IAudioDeviceService AudioDevices { get; init; }
        public required IShellFlyoutTriggerSource ShellFlyoutTriggers { get; init; }

        /// <summary>Where the volume key step lives; none unless a platform factory says otherwise.</summary>
        public IVolumeKeyStep VolumeKeyStep { get; init; } = new NullVolumeKeyStep();

        /// <summary>What this desktop lets MosaicShell do; every feature unless a platform factory says otherwise.</summary>
        public HostPlatform.DesktopFeatures Features { get; init; } = HostPlatform.DesktopFeatures.All;

        /// <summary>The desktop's switch for see-through surfaces; always on unless a platform factory says otherwise.</summary>
        public ITransparencyEffects TransparencyEffects { get; init; } = new AlwaysTransparencyEffects();

        /// <summary>The desktop's accent colour; the default blue unless a platform factory says otherwise.</summary>
        public ISystemAccent Accent { get; init; } = new DefaultSystemAccent();

        /// <summary>The icons of the installed apps; none unless a platform factory says otherwise.</summary>
        public IAppIcons AppIcons { get; init; } = new NoAppIcons();

        /// <summary>Locking, restarting and the like; none unless a platform factory says otherwise.</summary>
        public ISystemCommands SystemCommands { get; init; } = new NoSystemCommands();

        /// <summary>The open windows of the installed apps; none unless a platform factory says otherwise.</summary>
        public IRunningApps RunningApps { get; init; } = new NoRunningApps();

        /// <summary>The time, for whatever shows it.</summary>
        public TimeProvider Clock { get; init; } = TimeProvider.System;

        /// <summary>The computer's battery; none unless a platform factory says otherwise.</summary>
        public IBatteryService Battery { get; init; } = new NoBatteryService();

        /// <summary>Platform parts that serve no interface of their own but live as long as the services (Linux: the MPRIS export).</summary>
        public IReadOnlyList<IDisposable> Companions { get; init; } = [];

        public void Dispose()
        {
            // Companions read the services, so they go first.
            foreach (IDisposable companion in Companions)
            {
                companion.Dispose();
            }

            Audio.Dispose();
            AppAudio.Dispose();
            Media.Dispose();
            Hotkeys.Dispose();
            Metrics.Dispose();
            AudioLevels.Dispose();
            BrightnessChanges.Dispose();
            OsdSuppressor.Dispose();
            LegacyVolumeKeys.Dispose();
            Idle.Dispose();
            (Fullscreen as IDisposable)?.Dispose();
            (Accent as IDisposable)?.Dispose();
            LockKeys.Dispose();
            Airplane.Dispose();
            AudioDevices.Dispose();
            ShellFlyoutTriggers.Dispose();
        }

        /// <summary>
        /// The services for the OS this build runs on: the Windows set on Windows, the Linux set on Linux, otherwise
        /// <see cref="CreateUnsupportedPlatformDefaults"/> until that platform has its own.
        /// </summary>
        /// <param name="browserSources">See <c>CreateWindowsDefaults</c>; ignored where there is no browser bridge.</param>
        public static HostServices CreatePlatformDefaults(bool browserSources = false)
        {
#if WINDOWS
            return CreateWindowsDefaults(browserSources);
#else
            return OperatingSystem.IsLinux() ? CreateLinuxDefaults(browserSources) : CreateUnsupportedPlatformDefaults();
#endif
        }

        /// <summary>
        /// Finds the Native Translucency backend and sets <see cref="Capabilities.Platform.NativeTranslucencyPlatform"/>.
        /// Windows already knows it from the OS version. Linux asks KWin whether its blur effect is loaded, which takes a
        /// bus round trip, so the Host starts this at launch without waiting: flyouts shown before it finishes keep the
        /// frost, as they do wherever there is no backend.
        /// </summary>
        public static async Task DetectNativeTranslucencyAsync()
        {
#if WINDOWS
            await Task.CompletedTask.ConfigureAwait(false);
#else
            if (!OperatingSystem.IsLinux())
            {
                return;
            }

            bool hasX11Display = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));
            bool kwinBlur = hasX11Display && await Linux.KWinBlurProbe.IsBlurLoadedAsync().ConfigureAwait(false);
            Capabilities.Platform.NativeTranslucencyPlatform.Set(Capabilities.Platform.NativeTranslucencyPlatform.Resolve(
                isWindows: false,
                windowsSupportsWinUiAcrylic: false,
                isLinux: true,
                hasX11Display,
                kwinBlur));
#endif
        }

        /// <summary>
        /// On GNOME, starts the Host's presence (<see cref="Gnome.GnomeHubPresencePolicy"/>): MosaicShell's icon in the
        /// top bar, whose menu opens the Hub or quits. Null everywhere else, where the system tray does that.
        /// </summary>
        /// <param name="showHub">Brings the Hub forward; called on a bus thread.</param>
        /// <param name="quit">Quits MosaicShell; called on a bus thread.</param>
        /// <param name="modules">The top bar menu's module switches; called on a bus thread.</param>
        /// <param name="setModuleOn">Turns a module on or off from the top bar menu; called on a bus thread.</param>
        public static IDisposable? StartHubPresence(
            Action showHub,
            Action quit,
            Func<IReadOnlyList<HubShell.TrayModule>>? modules = null,
            Action<string, bool>? setModuleOn = null)
        {
#if WINDOWS
            return null;
#else
            if (!OperatingSystem.IsLinux() || !Xdg.XdgCurrentDesktop.IsGnome(Xdg.XdgCurrentDesktop.Current))
            {
                return null;
            }

            Linux.GnomeHubPresence presence = new(showHub, quit, modules: modules, setModuleOn: setModuleOn);
            presence.Start();
            return presence;
#endif
        }

        /// <summary>
        /// Every service present and inert: features report themselves unavailable rather than showing invented data.
        /// For a platform with no implementations yet, so the Host can start and draw.
        /// </summary>
        public static HostServices CreateUnsupportedPlatformDefaults()
        {
            return CreateInert(new NullMediaSessionService());
        }

#if !WINDOWS
        /// <summary>
        /// Linux: media from MPRIS players, shell flyout triggers and capability hotkeys from KDE's KGlobalAccel, Plasma
        /// pop-up suppression and screen brightness from PowerDevil (all on the session bus), lock keys from KWin's
        /// keystate protocol, master and per-app volume and the outputs through pactl, and output levels through parec; every
        /// other service inert until it has a Linux implementation.
        /// With browser sources, Grout's report is also published as the Host's own MPRIS player
        /// (<see cref="Mpris.GroutMprisBridge"/>), so Plasma's media controls get the page's cover too.
        /// </summary>
        /// <param name="browserSources">The Grout extension source beside MPRIS (the Host passes true; tests leave it off).</param>
        public static HostServices CreateLinuxDefaults(bool browserSources = false)
        {
            string? desktop = Xdg.XdgCurrentDesktop.Current;
            // One PowerDevil watcher serves both the value and its changes, as Windows' pair shares one service.
            Linux.KdeScreenBrightness brightness = new();

            // One pactl subscription serves per-app audio and the output devices; disposing it twice is harmless.
            Linux.PulseAppAudioService streams = new();
            Linux.KWinAppWindowActivator? windows = Xdg.XdgCurrentDesktop.IsPlasma(desktop) ? new() : null;
            Mpris.MprisMediaSessionService mpris = new(new Linux.DBusMprisBus(), new Mpris.MprisArtSource(),
                windows: windows);
            IMediaSessionService media;
            List<IDisposable> companions = [];
            if (browserSources)
            {
                IBrowserMediaSource[] browser = BrowserSourceStack.CreateLinux(() => mpris.Current);
                CompositeMediaSessionService composite = new(mpris, browser);
                if (Mpris.MprisExportPolicy.PublishesFor(desktop))
                {
                    companions.Add(new Mpris.GroutMprisBridge(
                        browser[0],
                        composite,
                        (busName, commands) => new Linux.DBusMprisExport(address: null, commands, busName: busName),
                        Mpris.MprisExportPolicy.DefaultArtCacheDirectory(),
                        () => mpris.ActiveProcessId,
                        LinuxDesktopEntryResolver()));
                }
                media = composite;
            }
            else
            {
                media = new CompositeMediaSessionService(mpris);
            }

            Linux.PortalAccentWatcher accent = new();
            accent.Start();
            return CreateInert(
                media,
                CreateLinuxShellFlyoutTriggers(desktop),
                CreateLinuxOsdSuppressor(desktop),
                new Linux.PulseAudioService(),
                brightness,
                brightness,
                companions,
                CreateLinuxHotkeys(desktop),
                CreateLinuxLockKeys(desktop),
                streams,
                new Linux.ParecAudioLevelService(),
                streams,
                new Linux.ProcSystemMetricsService(),
                Linux.XdgAutostartService.ForCurrentProcess(),
                CreateLinuxIdle(desktop),
                CreateLinuxFullscreenProbe(desktop),
                CreateLinuxAirplane(desktop),
                HostPlatform.DesktopFeatures.Resolve(isWindows: false, desktop),
                CreateLinuxVolumeKeyStep(desktop),
                accent,
                new Linux.SysfsBatteryService(),
                Linux.LinuxAppIcons.ForCurrentUser(),
                new Linux.LinuxSystemCommands(desktop, Linux.LinuxAppLauncher.IsOnPath),
                new Linux.LinuxRunningApps(windows, Linux.LinuxAppLauncher.Find));
        }

        /// <summary>Capability shortcuts through KDE's KGlobalAccel on Plasma; elsewhere none (GNOME has no route yet).</summary>
        public static IHotkeyService CreateLinuxHotkeys(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop) ? new Linux.KGlobalAccelHotkeyService() : new NullHotkeyService();
        }

        /// <summary>Media and volume key triggers through KGlobalAccel on Plasma; elsewhere none.</summary>
        public static IShellFlyoutTriggerSource CreateLinuxShellFlyoutTriggers(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop)
                ? new Linux.KGlobalAccelShellFlyoutTriggers()
                : new NullShellFlyoutTriggerSource();
        }

        /// <summary>The full-screen check through a KWin script on Plasma; elsewhere none.</summary>
        public static IFullscreenProbe CreateLinuxFullscreenProbe(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop) ? new Linux.KWinFullscreenProbe() : new NullFullscreenProbe();
        }

        /// <summary>
        /// The desktop's own volume key step: GNOME's media-keys setting, Plasma's plasmaparc, else none.
        /// </summary>
        private static IVolumeKeyStep CreateLinuxVolumeKeyStep(string? xdgCurrentDesktop)
        {
            return HostPlatform.VolumeKeyStepPolicy.Resolve(isWindows: false, xdgCurrentDesktop) switch
            {
                HostPlatform.VolumeKeyStepSource.Gnome => new Linux.GnomeVolumeKeyStep(),
                HostPlatform.VolumeKeyStepSource.Plasma => new Linux.PlasmaVolumeKeyStep(),
                _ => new NullVolumeKeyStep(),
            };
        }

        /// <summary>
        /// On GNOME, MosaicShell's Shell extension (GNOME has no API to hide its pop-ups); elsewhere Plasma's osdService
        /// and KWin route.
        /// </summary>
        public static INativeOsdSuppressor CreateLinuxOsdSuppressor(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsGnome(xdgCurrentDesktop)
                ? new Linux.GnomeOsdSuppressor()
                : new Linux.PlasmaOsdSuppressor();
        }

        /// <summary>
        /// On GNOME, Mutter's idle monitor (it has no ext_idle_notifier_v1); elsewhere the Wayland idle protocol.
        /// </summary>
        public static IIdleService CreateLinuxIdle(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsGnome(xdgCurrentDesktop)
                ? new Linux.MutterIdleService()
                : new Linux.WaylandIdleService();
        }

        /// <summary>
        /// On Plasma, KWin pushes each lock key change (keystate protocol); elsewhere (GNOME offers none) the keyboard LEDs
        /// are read.
        /// </summary>
        public static ILockKeysService CreateLinuxLockKeys(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop)
                ? new Linux.KWinKeystateLockKeys()
                : new Linux.LedLockKeysService();
        }

        /// <summary>
        /// On Plasma, its own airplane setting with the radios saying whether there is one to switch off; elsewhere the
        /// radios alone (every radio blocked), until a desktop's own setting is wired the same way.
        /// </summary>
        public static IAirplaneModeService CreateLinuxAirplane(string? xdgCurrentDesktop)
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop)
                ? new Linux.PlasmaAirplaneModeService(new Linux.RfkillAirplaneModeService())
                : new Linux.RfkillAirplaneModeService();
        }

        /// <summary>
        /// MPRIS in the same composite that Windows wraps SMTC in, so both platforms merge and present by one path.
        /// </summary>
        /// <summary>
        /// The browser's installed desktop entry for an app id and process (<see cref="Mpris.MprisExportPolicy.DesktopEntryFor"/>),
        /// remembered per pair: the bridge asks on every progress tick, and an install does not change under a running process.
        /// </summary>
        private static Func<string, int?, string> LinuxDesktopEntryResolver()
        {
            Linux.LinuxDesktopEntries entries = Linux.LinuxDesktopEntries.ForCurrentUser();
            System.Collections.Concurrent.ConcurrentDictionary<(string, int?), string> known = new();
            return (appId, pid) => known.GetOrAdd((appId, pid), key => Mpris.MprisExportPolicy.DesktopEntryFor(
                key.Item1,
                key.Item2 is int p ? Linux.LinuxDesktopEntries.ExecutablePath(p) : null,
                key.Item2 is int q ? Linux.LinuxDesktopEntries.FlatpakAppId(q) : null,
                entries.Exists));
        }

        /// <param name="busAddress">Null for the user's session bus; tests pass a private bus.</param>
        public static IMediaSessionService CreateLinuxMediaStack(string? busAddress = null)
        {
            return new CompositeMediaSessionService(
                new Mpris.MprisMediaSessionService(new Linux.DBusMprisBus(busAddress), new Mpris.MprisArtSource()));
        }
#endif

        private static HostServices CreateInert(
            IMediaSessionService media,
            IShellFlyoutTriggerSource? shellFlyoutTriggers = null,
            INativeOsdSuppressor? osdSuppressor = null,
            IAudioService? audio = null,
            IBrightnessService? brightness = null,
            IBrightnessChangeSource? brightnessChanges = null,
            IReadOnlyList<IDisposable>? companions = null,
            IHotkeyService? hotkeys = null,
            ILockKeysService? lockKeys = null,
            IAppAudioService? appAudio = null,
            IAudioLevelService? audioLevels = null,
            IAudioDeviceService? audioDevices = null,
            ISystemMetricsService? metrics = null,
            IAutostartService? autostart = null,
            IIdleService? idle = null,
            IFullscreenProbe? fullscreen = null,
            IAirplaneModeService? airplane = null,
            HostPlatform.DesktopFeatures? features = null,
            IVolumeKeyStep? volumeKeyStep = null,
            ISystemAccent? accent = null,
            IBatteryService? battery = null,
            IAppIcons? appIcons = null,
            ISystemCommands? systemCommands = null,
            IRunningApps? runningApps = null)
        {
            return new HostServices
            {
                VolumeKeyStep = volumeKeyStep ?? new NullVolumeKeyStep(),
                Accent = accent ?? new DefaultSystemAccent(),
                Battery = battery ?? new NoBatteryService(),
                AppIcons = appIcons ?? new NoAppIcons(),
                SystemCommands = systemCommands ?? new NoSystemCommands(),
                RunningApps = runningApps ?? new NoRunningApps(),
                Features = features ?? HostPlatform.DesktopFeatures.None,
                Audio = audio ?? new NullAudioService(),
                AppAudio = appAudio ?? new NullAppAudioService(),
                Brightness = brightness ?? new NullBrightnessService(),
                Media = media,
                Hotkeys = hotkeys ?? new NullHotkeyService(),
                Metrics = metrics ?? new NullSystemMetricsService(),
                AudioLevels = audioLevels ?? new NullAudioLevelService(),
                Autostart = autostart ?? new NullAutostartService(),
                BrightnessChanges = brightnessChanges ?? new NullBrightnessChangeSource(),
                OsdSuppressor = osdSuppressor ?? new NullNativeOsdSuppressor(),
                LegacyVolumeKeys = new NullLegacyMediaKeyHook(),
                Idle = idle ?? new NullIdleService(),
                Fullscreen = fullscreen ?? new NullFullscreenProbe(),
                LockKeys = lockKeys ?? new NullLockKeysService(),
                Airplane = airplane ?? new NullAirplaneModeService(),
                AudioDevices = audioDevices ?? new NullAudioDeviceService(),
                ShellFlyoutTriggers = shellFlyoutTriggers ?? new NullShellFlyoutTriggerSource(),
                Companions = companions ?? [],
            };
        }

#if WINDOWS
        /// <param name="browserSources">
        /// True only in the Host: it listens for the browser extension and falls back to reading the browser's like buttons
        /// through the accessibility tree. The Worker and tests, which build their own services, must not each open the
        /// extension's pipe or poll the browser.
        /// </param>
        public static HostServices CreateWindowsDefaults(bool browserSources = false)
        {
            WindowsBrightnessService brightness = new();
            return new HostServices
            {
                Audio = new WindowsAudioService(),
                AppAudio = new WindowsAppAudioService(),
                Brightness = brightness,
                Media = CreateMediaStack(browserSources),
                Hotkeys = new WindowsHotkeyService(),
                Metrics = new WindowsSystemMetricsService(),
                AudioLevels = new WindowsAudioLevelService(),
                Autostart = HostPlatform.AppPackagePolicy.AutostartRouteFor(HostPlatform.AppPackageInfo.Current)
                    == HostPlatform.AutostartRoute.StartupTask
                    ? new WindowsStartupTaskAutostartService()
                    : new WindowsAutostartService(),
                BrightnessChanges = new WindowsBrightnessChangeSource(brightness),
                OsdSuppressor = new WindowsNativeOsdSuppressor(),
                LegacyVolumeKeys = new WindowsLegacyMediaKeyHook(),
                VolumeKeyStep = new OwnHookVolumeKeyStep(),
                Idle = new WindowsIdleService(),
                Fullscreen = new WindowsFullscreenProbe(),
                LockKeys = new WindowsLockKeysService(),
                Airplane = new WindowsAirplaneModeService(),
                AudioDevices = new WindowsAudioDeviceService(),
                ShellFlyoutTriggers = new WindowsShellFlyoutHook(),
                TransparencyEffects = new WindowsTransparencyEffects(),
                Accent = new WindowsSystemAccent(),
                Battery = new WindowsBatteryService(),
                AppIcons = new WindowsAppIcons(),
                SystemCommands = new WindowsSystemCommands(),
                RunningApps = new WindowsRunningApps(),
            };
        }

        /// <summary>
        /// Windows SMTC, which carries title, artist and cover, plus (in the Host) the browser sources, which carry the like
        /// and dislike state SMTC does not have: see <see cref="BrowserSourceStack"/>.
        /// </summary>
        public static IMediaSessionService CreateMediaStack(bool browserSources = false)
        {
            WindowsMediaSessionService smtc = new();
            return browserSources
                ? new CompositeMediaSessionService(smtc, BrowserSourceStack.Create(() => smtc.Current))
                : new CompositeMediaSessionService(smtc);
        }
#endif
    }
}
