using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MosaicShell.Core;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.HubShell;
using MosaicShell.Core.Install;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Shp;
using MosaicShell.Core.Styles;
using MosaicShell.Core.Update;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.ViewModels
{
    public partial class MainViewModel : ViewModelBase
    {
        private readonly ModuleInstaller _installer = new();
        private readonly ITileRuntime _runtime;
        private readonly ModuleLauncher _launcher;
        private readonly HostServices _services;
        private readonly AvaloniaTileSurfaceHost? _tileHost;
        private readonly ICapabilityHost? _capabilityHost;

        private readonly IHostUiBridge _hostUi;

        public MainViewModel(
            ITileRuntime runtime,
            HostServices services,
            AvaloniaTileSurfaceHost? tileHost,
            ICapabilityHost? capabilityHost = null,
            IHostUiBridge? hostUi = null)
        {
            _runtime = runtime;
            _launcher = new ModuleLauncher(runtime);
            _services = services;
            _tileHost = tileHost;
            _capabilityHost = capabilityHost;
            _hostUi = hostUi ?? NullHostUiBridge.Instance;

            AppPaths.EnsureLayout();
            Hub = ModuleSettingsStore.Load("Hub", () => new HubSettings());

            TesseraAccentSwatches = [];
            foreach (TesseraAccentPreset preset in TesseraAccentColor.Presets)
            {
                TesseraAccentSwatches.Add(TesseraAccentSwatchVm.From(preset));
            }

            SyncTesseraAccentSwatches();
            PropertyChanged += OnTesseraSlotPropertyChanged;

            ModuleStyleOptions = [];

            RefreshLibrary();
            HostBuildLabel = HostBuildVersion.ReadCurrent();
            Navigate("Home");
        }

        public MainViewModel() : this(
            new TileRuntime(new NullTileHost()),
            HostServicesFakes.Create(),
            null)
        {
        }

        public ObservableCollection<TesseraAccentSwatchVm> TesseraAccentSwatches { get; }
        public ObservableCollection<LibraryItemViewModel> Modules { get; } = [];
        public ObservableCollection<LibraryItemViewModel> Widgets { get; } = [];
        public ObservableCollection<StyleDescriptor> ModuleStyleOptions { get; }
        public ObservableCollection<TesseraNamedChoice> TesseraPositionChoices { get; } =
        [
            new("TL", "Top left"),
            new("TC", "Top center"),
            new("TR", "Top right"),
            new("CL", "Center left"),
            new("CC", "Center"),
            new("CR", "Center right"),
            new("BL", "Bottom left"),
            new("BC", "Bottom center"),
            new("BR", "Bottom right"),
        ];
        public HubSettings Hub { get; }

        [ObservableProperty] private string _selectedPage = "Home";
        [ObservableProperty] private bool _isHome = true;
        [ObservableProperty] private bool _isSettings;
        [ObservableProperty] private bool _isAbout;
        [ObservableProperty] private bool _isModuleConfig;
        [ObservableProperty] private string _statusMessage = "Ready";
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _serviceProbe = "";
        [ObservableProperty] private string _configModuleId = "";
        [ObservableProperty] private string _configModuleTitle = "";
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TesseraMaterialSelectable))]
        [NotifyPropertyChangedFor(nameof(TesseraMaterialFixedNote))]
        private string _moduleStyle = "DEFAULT";
        [ObservableProperty] private StyleDescriptor? _selectedModuleStyle;
        [ObservableProperty] private bool _tesseraLegacyVol = true;
        [ObservableProperty] private bool _showTesseraExtras;
        [ObservableProperty] private string _configUsageSummary = "";
        [ObservableProperty] private string _configHowToTrigger = "";
        [ObservableProperty] private bool _tesseraConfigPreviewReady;

        public ObservableCollection<string> LaunchTargetChoices { get; } = [];

        [ObservableProperty] private TesseraNamedChoice? _selectedTesseraPosition;
        [ObservableProperty] private string _tesseraPosition = "CR";
        [ObservableProperty] private decimal _tesseraMonitorIndex = 1;
        [ObservableProperty] private int _tesseraAni = 2;
        [ObservableProperty] private string _tesseraAniDir = "Right";
        [ObservableProperty] private string _tesseraAniEase = TesseraFlyoutAnimationPolicy.DefaultEase;
        [ObservableProperty] private string _tesseraEaseFamily = TesseraFlyoutAnimationPolicy.DefaultEaseFamily;
        [ObservableProperty] private string _tesseraEaseVariant = TesseraFlyoutAnimationPolicy.DefaultEaseVariant;
        [ObservableProperty] private int _tesseraAniSteps = TesseraFlyoutAnimationPolicy.DefaultAniSteps;
        [ObservableProperty] private int _tesseraAnimationDisplacement = TesseraFlyoutAnimationPolicy.DefaultDisplacementPx;
        private bool _syncingEaseParts;
        [ObservableProperty] private bool _tesseraMediaStrip = true;
        [ObservableProperty] private string _tesseraAccentHex = "";
        [ObservableProperty] private decimal _tesseraLegacyStepPercent = 2;

        /// <summary>Who owns the volume key step on this desktop (<see cref="VolumeKeyStepPolicy"/>).</summary>
        public ISystemAccent SystemAccent => _services.Accent;

        public VolumeKeyStepSource VolumeStepSource => _services.VolumeKeyStep.Source;

        /// <summary>The key hook switch exists only where Tessera steps the volume itself (Windows).</summary>
        public bool ShowLegacyHookSwitch => VolumeKeyStepPolicy.HasHookSwitch(VolumeStepSource);

        public bool VolumeStepEditable =>
            VolumeStepSource != VolumeKeyStepSource.None && (!ShowLegacyHookSwitch || TesseraLegacyVol);

        public int VolumeStepMax => VolumeKeyStepPolicy.Range(VolumeStepSource).Max;

        public string VolumeStepHint => VolumeKeyStepPolicy.Hint(VolumeStepSource);

        partial void OnTesseraLegacyVolChanged(bool value) => OnPropertyChanged(nameof(VolumeStepEditable));
        [ObservableProperty] private bool _autostartEnabled;
        [ObservableProperty] private bool _closeMinimizesToTray = true;
        [ObservableProperty] private string _updateStatus = "";
        [ObservableProperty] private string _hostBuildLabel = HostBuildVersionPolicy.LocalDevLabel;

        /// <summary>The real data root (honours <c>MOSAICSHELL_HOME</c> and the platform's local app data).</summary>
        public string DataFolderPath => AppPaths.RootDirectory;

        public void RestoreSessions()
        {
            foreach (TileSessionState s in SessionStore.Load())
            {
                if (!ModuleCatalog.IsInstalled(s.ModuleId))
                {
                    continue;
                }

                if (ModuleCatalog.IsCapability(s.ModuleId))
                {
                    continue; // capabilities use daemon, not tile sessions
                }

                _ = _runtime.Start(s.ModuleId);
            }
            RefreshLibrary();
        }

        public void RefreshArmedState()
        {
            RefreshLibrary();
        }

        public bool IsModuleConfigOpening { get; private set; }

        /// <summary>Where a module's page was opened from, for when the module is removed there.</summary>
        private string _pageBeforeModule = "Home";

        [RelayCommand]
        private void Navigate(string page)
        {
            // Accept legacy Discover/Library names from older links
            if (page == "Discover")
            {
                page = "Home";
            }

            // The Tiles library became two lists: Modules (capabilities) and Widgets.
            if (page is "Library" or "Tiles" or "AddModules")
            {
                page = "Modules";
            }

            SelectedPage = page;
            IsHome = page == "Home";
            IsModulesList = page == "Modules";
            IsWidgetsList = page == "Widgets";
            IsSettings = page == "Settings";
            IsAbout = page == "About";
            IsModuleConfig = page == "ModuleConfig";
            IsFirstRunPage = page == "FirstRun";
            if (!IsModuleConfig)
            {
                TesseraConfigPreviewReady = false;
                CloseModulePage();
            }

            if (IsHome || IsModulesList || IsWidgetsList)
            {
                RefreshLibrary();
            }
            else
            {
                RefreshShell();
            }

            if (IsSettings)
            {
                RefreshSettingsPage();
                SyncServiceProbe();
                AutostartEnabled = _services.Autostart.IsEnabled;
            }
        }

        [RelayCommand]
        private void SelectTesseraAccent(string? hex)
        {
            TesseraAccentHex = TesseraAccentColor.NormalizeOrEmpty(hex);
        }

        partial void OnTesseraAccentHexChanged(string value) => SyncTesseraAccentSwatches();

        private void SyncTesseraAccentSwatches()
        {
            foreach (TesseraAccentSwatchVm swatch in TesseraAccentSwatches)
            {
                swatch.IsSelected = TesseraAccentColor.MatchesPreset(TesseraAccentHex, new TesseraAccentPreset(swatch.Name, swatch.Hex));
            }
        }

        [RelayCommand]
        private void OpenModuleConfig(LibraryItemViewModel? item)
        {
            if (item is null)
            {
                return;
            }

            OpenModuleConfigById(item.Id);
        }

        /// <summary>Opened from overlay context menu (Configure in Hub).</summary>
        public void OpenModuleConfigById(string moduleId)
        {
            if (!ModuleCatalog.TryGet(moduleId, out ModuleInfo? info) || info is null)
            {
                return;
            }

            if (IsModuleConfigOpening)
            {
                return;
            }

            if (IsModuleConfig && ConfigModuleId.Equals(moduleId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            IsModuleConfigOpening = true;
            TesseraConfigPreviewReady = false;
            try
            {
                if (!IsModuleConfig)
                {
                    // Not the first run's page, which is over by then.
                    _pageBeforeModule = IsHome ? "Home" : ModuleCatalog.IsCapability(info.Id) ? "Modules" : "Widgets";
                }

                CloseModulePage();
                ConfigModuleId = info.Id;
                ConfigModuleTitle = info.DisplayName;
                ModulePage = CreateModulePage(info);
                ModuleStyleOptions.Clear();
                foreach (StyleDescriptor style in StyleCatalog.For(info.Id))
                {
                    ModuleStyleOptions.Add(style);
                }

                ShowTesseraExtras = ModuleIds.IsTessera(info.Id);
                ConfigUsageSummary = ModuleUsageGuide.Summary(info.Id);
                ConfigHowToTrigger = ModuleUsageGuide.HowToTrigger(info.Id, _services.Features);

                using (TesseraStylePreview.EnterSuspendRebuild())
                {
                    Navigate("ModuleConfig");
                    LoadModuleConfigFields(info);
                    if (ShowTesseraExtras && HasModulePage)
                    {
                        StartTesseraSlots();
                    }
                }
            }
            finally
            {
                IsModuleConfigOpening = false;
                if (ShowTesseraExtras)
                {
                    Dispatcher.UIThread.Post(
                        () => TesseraConfigPreviewReady = true,
                        DispatcherPriority.Background);
                }
            }
        }

        private void LoadModuleConfigFields(ModuleInfo info)
        {
            if (ShowTesseraExtras)
            {
                TesseraSettings s = ModuleSettingsStore.Load(ModuleIds.Tessera, () => new TesseraSettings());
                ModuleStyle = StyleIds.Normalize(s.Style);
                TesseraLegacyVol = s.UseLegacyVolumeHooks;
                TesseraPosition = string.IsNullOrWhiteSpace(s.Position) ? "TL" : s.Position.ToUpperInvariant();
                SelectedTesseraPosition = TesseraPositionChoices.FirstOrDefault(c => c.Code == TesseraPosition)
                                          ?? TesseraPositionChoices[0];
                TesseraMonitorIndex = Math.Clamp(s.MonitorIndex, 1, 8);
                TesseraAni = s.Ani;
                TesseraAniDir = s.AniDir;
                TesseraAniEase = TesseraFlyoutAnimationPolicy.NormalizeEase(s.AniEase);
                ApplyEasePartsFromStored(TesseraAniEase);
                TesseraAniSteps = TesseraFlyoutAnimationPolicy.NormalizeAniSteps(s.AniSteps);
                TesseraAnimationDisplacement =
                    TesseraFlyoutAnimationPolicy.NormalizeDisplacementPx(s.AnimationDisplacement);
                RefreshTesseraMotion();
                SyncTesseraPreview(s);
                LoadTesseraMaterial(s);
                TesseraAccentHex = s.AccentColor ?? "";
                decimal stepPct = s.LegacyVolumeStep <= 1.0
                    ? (decimal)Math.Round(s.LegacyVolumeStep * 100)
                    : (decimal)Math.Round(s.LegacyVolumeStep);
                TesseraLegacyStepPercent = Math.Clamp(stepPct < 1 ? 2 : stepPct, 1, 25);
                if (!VolumeKeyStepPolicy.HasHookSwitch(VolumeStepSource) && _services.VolumeKeyStep.Read() is int desktopStep)
                {
                    TesseraLegacyStepPercent = VolumeKeyStepPolicy.Clamp(VolumeStepSource, desktopStep);
                }
            }
            else
            {
                ModuleStyle = StyleIds.Normalize(StyleCatalog.DefaultFor(info.Id));
            }

            if (ModuleStyleOptions.Count > 0
                && !ModuleStyleOptions.Any(d => d.StyleId.Equals(ModuleStyle, StringComparison.OrdinalIgnoreCase)))
            {
                ModuleStyle = ModuleStyleOptions[0].StyleId;
            }

            SyncSelectedModuleStyle();
        }

        private void SyncSelectedModuleStyle()
        {
            SelectedModuleStyle = ModuleStyleOptions.FirstOrDefault(d =>
                d.StyleId.Equals(ModuleStyle, StringComparison.OrdinalIgnoreCase))
                ?? ModuleStyleOptions.FirstOrDefault();
            if (SelectedModuleStyle is not null)
            {
                ModuleStyle = SelectedModuleStyle.StyleId;
            }
        }

        partial void OnSelectedModuleStyleChanged(StyleDescriptor? value)
        {
            if (IsModuleConfigOpening || value is null) return;
            if (!ModuleStyle.Equals(value.StyleId, StringComparison.OrdinalIgnoreCase))
                ModuleStyle = value.StyleId;
        }

        partial void OnModuleStyleChanged(string value)
        {
            if (IsModuleConfigOpening) return;
            var normalized = StyleIds.Normalize(value);
            if (!string.Equals(normalized, value, StringComparison.Ordinal))
            {
                ModuleStyle = normalized;
                return;
            }
            var match = ModuleStyleOptions.FirstOrDefault(d =>
                d.StyleId.Equals(normalized, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !ReferenceEquals(SelectedModuleStyle, match))
                SelectedModuleStyle = match;
        }

        [RelayCommand]
        private void PreviewTesseraFlyout()
        {
            // Every change is already saved; write any that is still waiting out its pause.
            if (ModulePage is not null)
            {
                _ = ModulePage.FlushAsync();
            }

            TesseraSettings settings = TesseraFlyoutRequestBuilder.LoadSettings();
            // Preview: no focus dim (its Z-order fights the transparent topmost flyout), land on Host's monitor.
            settings.UseFocusDim = false;
            FlyoutRequest request = new TesseraFlyoutRequestBuilder().Build(_services, settings, FlyoutKinds.Volume);
            request = request with { MonitorIndex = ResolveHostMonitorIndex(settings.MonitorIndex) };
            _hostUi.PreviewFlyout(request);
            StatusMessage =
                $"Tessera preview → monitor {request.MonitorIndex}. If blank, check {AppPaths.FlyoutLogPath}";
        }

        private static int ResolveHostMonitorIndex(int fallback)
        {
            try
            {
                if (Application.Current?.ApplicationLifetime
                    is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                    || desktop.MainWindow is not { } main)
                {
                    return Math.Clamp(fallback, 1, 8);
                }

                List<Screen> screens = main.Screens?.All?.ToList() ?? [];
                if (screens.Count == 0)
                {
                    return Math.Clamp(fallback, 1, 8);
                }

                Screen screen = main.Screens?.ScreenFromWindow(main) ?? screens.FirstOrDefault(s => s.IsPrimary) ?? screens[0];
                int idx = screens.FindIndex(s => s.WorkingArea == screen.WorkingArea && Math.Abs(s.Scaling - screen.Scaling) < 0.001);
                return idx >= 0 ? idx + 1 : Math.Clamp(fallback, 1, 8);
            }
            catch
            {
                return Math.Clamp(fallback, 1, 8);
            }
        }

        partial void OnSelectedTesseraPositionChanged(TesseraNamedChoice? value)
        {
            if (value is not null) TesseraPosition = value.Code;
        }

        partial void OnTesseraEaseFamilyChanged(string value)
        {
            if (_syncingEaseParts) return;
            SyncAniEaseFromParts();
        }

        partial void OnTesseraEaseVariantChanged(string value)
        {
            if (_syncingEaseParts) return;
            SyncAniEaseFromParts();
        }

        private void ApplyEasePartsFromStored(string ease)
        {
            (string? family, string? variant) = TesseraFlyoutAnimationPolicy.SplitEase(ease);
            _syncingEaseParts = true;
            try
            {
                TesseraEaseFamily = family;
                TesseraEaseVariant = variant;
            }
            finally
            {
                _syncingEaseParts = false;
            }
        }

        private void SyncAniEaseFromParts()
        {
            TesseraAniEase = TesseraFlyoutAnimationPolicy.ComposeEase(TesseraEaseFamily, TesseraEaseVariant);
        }

        private void EnsureLaunchTargetsLoaded()
        {
            if (LaunchTargetChoices.Count > 0)
            {
                return;
            }

            foreach (string label in LaunchTargetCatalog.DisplayLabels())
            {
                LaunchTargetChoices.Add(label);
            }
        }

        /// <summary>Arms the capability if needed and opens its overlay so its effect can be seen.</summary>
        private async Task OpenOverlayPreviewAsync(string id)
        {
            if (_capabilityHost is null)
            {
                return;
            }

            bool ok = _capabilityHost.IsArmed(id) || await _capabilityHost.ArmAsync(id);
            if (!ok)
            {
                StatusMessage = $"Could not turn on {id} to show it. If it is not added yet, add it from Modules first.";
                return;
            }

            string? err = _capabilityHost.GetHotkeyError(id);
            if (!string.IsNullOrWhiteSpace(err))
            {
                StatusMessage = err;
            }

            if (ModuleIds.IsTessera(id))
            {
                PreviewTesseraFlyout();
                return;
            }

            if (_runtime.IsRunning(id))
            {
                _tileHost?.Focus(id);
            }
            else
            {
                _ = _runtime.Start(id);
            }

            StatusMessage = id.Equals("Slate", StringComparison.OrdinalIgnoreCase)
                ? "Slate is on screen. Move the mouse or press a key to close it."
                : string.IsNullOrWhiteSpace(err)
                    ? $"{id} overlay opened. Hotkey: {ModuleUsageGuide.CurrentHotkey(id)}"
                    : err;
            RefreshLibrary();
        }

        [RelayCommand]
        private void OpenGitHub()
        {
            try
            {
                _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "https://github.com/uairhahs/MosaicShell",
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }

        [RelayCommand]
        private void ToggleAutostart()
        {
            AutostartEnabled = !AutostartEnabled;
            _services.Autostart.SetEnabled(AutostartEnabled, StartInTray);
            StatusMessage = AutostartEnabled
                ? "MosaicShell will start when you sign in."
                : "MosaicShell will not start when you sign in.";
        }

        /// <summary>The Settings switch: whether a start at sign-in leaves this window closed.</summary>
        public bool StartInTray
        {
            get => Hub.StartInTray;
            set
            {
                if (Hub.StartInTray == value)
                {
                    return;
                }

                Hub.StartInTray = value;
                ModuleSettingsStore.Save("Hub", Hub);
                if (AutostartEnabled)
                {
                    _services.Autostart.SetEnabled(true, value);
                }

                OnPropertyChanged();
            }
        }

        [RelayCommand]
        private void SetCloseMinimizesToTray(string? value)
        {
            bool minimize = !string.Equals(value, "exit", StringComparison.OrdinalIgnoreCase);
            CloseMinimizesToTray = minimize;
            Hub.CloseMinimizesToTray = minimize;
            ModuleSettingsStore.Save("Hub", Hub);
            StatusMessage = minimize
                ? "Close button minimizes to tray."
                : "Close button exits the app.";
        }

        /// <summary>The Settings toggle: whether the OS reduce-motion setting turns flyout slides into fades.</summary>
        public bool FollowSystemReducedMotion
        {
            get => Hub.FollowSystemReducedMotion;
            set
            {
                if (Hub.FollowSystemReducedMotion == value)
                {
                    return;
                }

                Hub.FollowSystemReducedMotion = value;
                Theming.ReducedMotion.FollowSystem = value;
                ModuleSettingsStore.Save("Hub", Hub);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsReducedMotionInEffect));
                OnPropertyChanged(nameof(TesseraMotionSettingsOpacity));
            }
        }

        /// <summary>Reduced motion is on and the system asks for it, so Tessera's motion settings change nothing.</summary>
        public bool IsReducedMotionInEffect => Theming.ReducedMotion.IsOn;

        public string ReducedMotionNotice => Core.HostPlatform.ReducedMotionPolicy.MotionSettingsNotice;

        public double TesseraMotionSettingsOpacity =>
            IsReducedMotionInEffect ? Core.HostPlatform.ReducedMotionPolicy.MotionSettingsDimmedOpacity : 1;

        /// <summary>What the OS says now, so the Settings row can tell whether turning it on changes anything.</summary>
        public string ReducedMotionStatus => Theming.ReducedMotion.SystemReduced
            ? "Your system's animation effects are off, so this is in effect while it is on."
            : "Your system's animation effects are on, so this changes nothing right now.";

        partial void OnCloseMinimizesToTrayChanged(bool value)
        {
            OnPropertyChanged(nameof(CloseHint));

            // Keep Hub in sync when bound ToggleButton/CheckBox flips the property
            if (Hub.CloseMinimizesToTray == value) return;
            Hub.CloseMinimizesToTray = value;
            ModuleSettingsStore.Save("Hub", Hub);
        }

        [RelayCommand]
        private async Task CheckUpdatesAsync()
        {
            Core.HostPlatform.UpdateRoute route = CurrentUpdateRoute;
            if (route == Core.HostPlatform.UpdateRoute.Store)
            {
                // Setup from GitHub would install a second MosaicShell beside the Store package.
                UpdateStatus = "The Microsoft Store keeps this copy up to date. Opened its Store page.";
                StatusMessage = UpdateStatus;
                TryOpenUrl(Core.HostPlatform.AppPackagePolicy.StoreProductPage);
                return;
            }

            IsBusy = true;
            UpdateStatus = "Checking...";
            try
            {
                using HttpClient http = new() { Timeout = TimeSpan.FromMinutes(5) };
                UpdateCheckResult result = await UpdateChecker.CheckGitHubAsync(http, currentVersion: HostBuildLabel);
                UpdateStatus = result.Summary;
                StatusMessage = UpdateStatus;
                if (!result.UpdateAvailable)
                {
                    return;
                }

                UpdateBanner = HubBanner.UpdateReady(result.LatestVersion ?? "");

                LinuxInstall? linux = route == Core.HostPlatform.UpdateRoute.InstallScript ? LinuxInstall.Find(AppContext.BaseDirectory) : null;
                if (route == Core.HostPlatform.UpdateRoute.InstallScript && linux is null)
                {
                    UpdateStatus += ". Opened the install instructions.";
                    StatusMessage = UpdateStatus;
                    TryOpenUrl(Core.HostPlatform.AppPackagePolicy.LinuxInstallPage);
                    return;
                }

                if (linux is null && string.IsNullOrWhiteSpace(result.SetupDownloadUrl))
                {
                    UpdateStatus += "; no Setup.exe on release (opening release page).";
                    StatusMessage = UpdateStatus;
                    if (!string.IsNullOrWhiteSpace(result.ReleaseUrl))
                    {
                        TryOpenUrl(result.ReleaseUrl!);
                    }

                    return;
                }

                if (!await ConfirmUpdateAsync(result.LatestVersion!))
                {
                    UpdateStatus = "Update cancelled.";
                    StatusMessage = UpdateStatus;
                    return;
                }

                if (linux is not null)
                {
                    await UpdateLinuxInstallAsync(linux, result.LatestVersion!);
                    return;
                }

                UpdateStatus = "Downloading Setup...";
                StatusMessage = UpdateStatus;
                string setupPath = await UpdateChecker.DownloadSetupAsync(http, result);

                UpdateStatus = "Launching Setup...";
                StatusMessage = UpdateStatus;
                _ = HostUpdateApplier.LaunchSetup(setupPath);
                UpdateStatus = "Setup started. Host will close for upgrade.";
                StatusMessage = UpdateStatus;

                // Give Setup a moment to start before we exit (Inno /CLOSEAPPLICATIONS also closes us).
                await Task.Delay(750);
                if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                {
                    desktop.Shutdown();
                }
            }
            catch (Exception ex)
            {
                UpdateStatus = $"Update failed: {ex.Message}";
                StatusMessage = UpdateStatus;
            }
            finally { IsBusy = false; }
        }

        private static async Task<bool> ConfirmUpdateAsync(string version)
        {
            return Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } hub }
                && await new Views.UpdatePrompt(version, HubSettingsLayout.UpdateSteps(OperatingSystem.IsWindows())).ShowDialog<bool>(hub);
        }

        /// <summary>Runs the install script. It stops this Host once the download is checked, so coming back means it did not update.</summary>
        internal async Task UpdateLinuxInstallAsync(LinuxInstall install, string version)
        {
            UpdateStatus = $"Downloading {version}. MosaicShell restarts when it is ready.";
            StatusMessage = UpdateStatus;
            string log = LinuxInstall.LogPath;
            _ = Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            using System.Diagnostics.Process script = System.Diagnostics.Process.Start(install.CreateStartInfo(version, log))
                ?? throw new InvalidOperationException("the install script did not start");
            await script.WaitForExitAsync();
            UpdateStatus = script.ExitCode == 0
                ? $"MosaicShell {version} is installed. Restart MosaicShell to use it."
                : $"Update failed: {LinuxInstall.FailureIn(await File.ReadAllTextAsync(log))}";
            StatusMessage = UpdateStatus;
        }

        private static void TryOpenUrl(string url)
        {
            try
            {
                _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch { /* ignore */ }
        }

        [RelayCommand]
        private void ImportShp()
        {
            string? path = Environment.GetEnvironmentVariable("MOSAICSHELL_SHP");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                StatusMessage = "Set MOSAICSHELL_SHP to the path of an .shp file to import it.";
                return;
            }
            ShpImportResult result = ShpImporter.Import(path);
            StatusMessage = result.Message;
        }

        private void SyncServiceProbe()
        {
            try
            {
                SystemMetricsSnapshot m = _services.Metrics.Sample();
                string media = _services.Media.Current?.Title ?? "(none)";
                string armed = _capabilityHost is null ? "0" : string.Join(",", _capabilityHost.ArmedModuleIds);
                ServiceProbe =
                    $"CPU {m.CpuPercent:0}% · RAM {m.RamUsedPercent:0}% · Vol {_services.Audio.MasterVolume:0%} · Media {media} · Armed [{armed}]";
            }
            catch (Exception ex)
            {
                ServiceProbe = ex.Message;
            }
        }

        private void RefreshLibrary()
        {
            Modules.Clear();
            Widgets.Clear();
            List<LibraryItemViewModel> modules = [.. ModuleCatalog.Modules.Select(m =>
                LibraryItemViewModel.From(m, running: false, armed: _capabilityHost?.IsArmed(m.Id) == true))];
            List<LibraryItemViewModel> widgets = [.. ModuleCatalog.Widgets.Select(w =>
                LibraryItemViewModel.From(w, running: _runtime.IsRunning(w.Id), armed: false))];

            // Every one of the kind, sorted by state: on, then installed and off, then not added.
            foreach (LibraryItemViewModel item in ModuleListOrder.Sort(modules, static i => i.ListState, static i => i.Id))
            {
                Modules.Add(item);
            }

            foreach (LibraryItemViewModel item in ModuleListOrder.Sort(widgets, static i => i.ListState, static i => i.Id))
            {
                Widgets.Add(item);
            }

            ApplyLibrarySearch();
            RefreshShell();
        }

        private sealed class NullTileHost : ITileSurfaceHost
        {
            public bool Show(string moduleId, out string? error) { error = "design-time"; return false; }
            public void Focus(string moduleId) { }
            public void Close(string moduleId) { }
        }
    }

    public partial class LibraryItemViewModel : ObservableObject
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Description { get; init; }
        public required MaterialIconKind GlyphKind { get; init; }
        public required IBrush GlyphBrush { get; init; }
        public bool IsCapability { get; init; }

        public string SettingsAutomationName => $"{Name} settings";

        [ObservableProperty] private bool _isInstalled;
        [ObservableProperty] private bool _isInstalling;
        [ObservableProperty] private bool _isRunning;
        [ObservableProperty] private bool _isArmed;
        [ObservableProperty] private bool _isShownBySearch = true;

        public void ApplyNotInstalled()
        {
            IsInstalled = false;
            IsRunning = false;
            IsArmed = false;
        }

        public void ApplyInstalled()
        {
            IsInstalled = true;
            IsRunning = false;
            IsArmed = false;
        }

        public void ApplyRunning(bool running)
        {
            IsRunning = running;
        }

        public void ApplyArmed(bool armed)
        {
            IsArmed = armed;
        }

        public static LibraryItemViewModel From(ModuleInfo info, bool running = false, bool armed = false)
        {
            bool installed = ModuleCatalog.IsInstalled(info.Id);
            bool isCap = info.Kind is ModuleKind.Capability or ModuleKind.Hybrid;
            HubGlyph glyph = HubGlyphCatalog.ForModule(info.Id);
            LibraryItemViewModel item = new()
            {
                Id = info.Id,
                Name = info.DisplayName,
                Description = info.Description,
                GlyphKind = HubGlyphUi.Kind(glyph),
                GlyphBrush = HubGlyphUi.Brush(glyph),
                IsCapability = isCap,
                IsInstalled = installed,
                IsRunning = running && installed && !isCap,
                IsArmed = armed && installed && isCap,
            };
            return item;
        }
    }

    public sealed record TesseraNamedChoice(string Code, string Label)
    {
        public override string ToString()
        {
            return Label;
        }
    }

    public sealed partial class TesseraAccentSwatchVm : ObservableObject
    {
        public required string Name { get; init; }
        public required string Hex { get; init; }
        public required IBrush Fill { get; init; }
        public bool IsSystem { get; init; }

        [ObservableProperty] private bool _isSelected;

        public static TesseraAccentSwatchVm From(TesseraAccentPreset preset)
        {
            return new()
            {
                Name = preset.Name,
                Hex = preset.Hex,
                IsSystem = preset.IsSystem,
                Fill = preset.IsSystem ? SystemFill() : new SolidColorBrush(Color.Parse(TesseraAccentColor.NormalizeOrEmpty(preset.Hex))),
            };
        }

        private static IBrush SystemFill()
        {
            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
            {
                new GradientStop(Color.Parse("#CBA6F7"), 0),
                new GradientStop(Color.Parse("#89B4FA"), 0.5),
                new GradientStop(Color.Parse("#94E2D5"), 1),
            }
            };
        }
    }
}
