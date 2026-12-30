using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using MosaicShell.Core;
using MosaicShell.Core.HubShell;
using MosaicShell.Core.Services;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Update;

namespace MosaicShell.Host.ViewModels
{
    /// <summary>
    /// The Settings page in its sections (<see cref="HubSettingsLayout"/>): General, Updates, Browser media, Diagnostics.
    /// Texts that depend on the desktop or on Grout come from Core.
    /// </summary>
    public partial class MainViewModel
    {
        public CloseChoice KeepRunningChoice => HubSettingsLayout.CloseChoices(_services.Features)[0];

        public CloseChoice QuitChoice => HubSettingsLayout.CloseChoices(_services.Features)[1];

        public StartInTrayText StartInTrayText => HubSettingsLayout.StartInTray(_services.Features);

        /// <summary>The Settings switch: whether a start looks for a newer release.</summary>
        public bool CheckForUpdatesAtStart
        {
            get => Hub.CheckForUpdatesAtStart;
            set
            {
                if (Hub.CheckForUpdatesAtStart == value)
                {
                    return;
                }

                Hub.CheckForUpdatesAtStart = value;
                ModuleSettingsStore.Save("Hub", Hub);
                OnPropertyChanged();
            }
        }

        public bool OffersUpdateCheckAtStart => StartupUpdateCheckPolicy.IsOffered(CurrentUpdateRoute);

        /// <summary>The start's own check, when the switch is on and this copy updates from GitHub.</summary>
        public async Task CheckForUpdatesAtStartAsync()
        {
            if (!StartupUpdateCheckPolicy.Runs(CheckForUpdatesAtStart, CurrentUpdateRoute, HostBuildLabel))
            {
                return;
            }

            using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
            await AnnounceUpdateAsync(http);
        }

        /// <summary>
        /// Shows Home's banner when there is a newer release, and says nothing otherwise: nobody asked, so being up to date
        /// or offline is not news.
        /// </summary>
        internal async Task AnnounceUpdateAsync(HttpClient http)
        {
            UpdateCheckResult result = await UpdateChecker.CheckGitHubAsync(http, currentVersion: HostBuildLabel);
            if (result.UpdateAvailable)
            {
                UpdateStatus = result.Summary;
                UpdateBanner = HubBanner.UpdateReady(result.LatestVersion ?? "");
            }
        }

        private static Core.HostPlatform.UpdateRoute CurrentUpdateRoute => Core.HostPlatform.AppPackagePolicy.UpdateRouteFor(
            OperatingSystem.IsWindows(), Core.HostPlatform.AppPackageInfo.Current);

        public string UpdateHint => HubSettingsLayout.UpdateHint(OperatingSystem.IsWindows(), Core.HostPlatform.AppPackageInfo.Current);

        /// <summary>How many browsers Grout is connected from; null when this build has no browser bridge.</summary>
        private int? BrowserConnections => _services.Media is IBrowserConnectionStatus status ? status.BrowserConnections : null;

        /// <summary>Null where Grout uses native messaging, which needs no pairing.</summary>
        private IBrowserPairing? GroutPairing => (_services.Media as IBrowserPairingSource)?.Pairing;

        /// <summary>
        /// Browser media's section. Replaced only when something changed, so a button does not lose the keyboard's focus at
        /// every look.
        /// </summary>
        public GroutSettingsView Grout { get; private set; } = new(GroutLight.None, "");

        public ObservableCollection<PairedBrowserInfo> PairedBrowsers { get; } = [];

        public bool IsGroutConnected => Grout.Light == GroutLight.Connected;

        public bool IsGroutDisconnected => Grout.Light == GroutLight.Disconnected;

        public bool IsGroutWaiting => Grout.Light == GroutLight.Waiting;

        public bool OffersMainPairing => Grout is { PairIsMain: true, PairLabel: not null };

        public bool OffersOtherPairing => Grout is { PairIsMain: false, PairLabel: not null };

        /// <summary>Where the Host and Worker write their logs.</summary>
        public string LogFolderPath => AppPaths.CacheDirectory;

        /// <summary>How often Grout's light is read again while Settings is open, so it follows the connection.</summary>
        public static readonly TimeSpan GroutRefreshInterval = TimeSpan.FromSeconds(2);

        private DispatcherTimer? _settingsRefresh;

        /// <summary>
        /// Reads the live parts of Settings when the page opens, then keeps reading Grout's state while it stays open:
        /// a browser can connect or go away with the page in front of you.
        /// </summary>
        private void RefreshSettingsPage()
        {
            if (_settingsRefresh is null)
            {
                if (GroutPairing is { } pairing)
                {
                    // A code has to be there the moment the browser asks, not at the next look.
                    pairing.PairingChanged += (_, _) => Dispatcher.UIThread.Post(RefreshGroutStatus);
                }

                _settingsRefresh = new DispatcherTimer { Interval = GroutRefreshInterval };
                _settingsRefresh.Tick += (_, _) =>
                {
                    if (IsSettings)
                    {
                        RefreshGroutStatus();
                    }
                    else
                    {
                        _settingsRefresh.Stop();
                    }
                };
            }

            _settingsRefresh.Start();
            RefreshGroutStatus();
        }

        private void RefreshGroutStatus()
        {
            GroutSettingsView next = HubSettingsLayout.GroutView(BrowserConnections, GroutPairing?.Pairing);
            if (!PairedBrowsers.SequenceEqual(next.Browsers))
            {
                PairedBrowsers.Clear();
                foreach (PairedBrowserInfo browser in next.Browsers)
                {
                    PairedBrowsers.Add(browser);
                }
            }

            next = next with { Browsers = [] };
            if (next == Grout)
            {
                return;
            }

            Grout = next;
            OnPropertyChanged(nameof(Grout));
            OnPropertyChanged(nameof(IsGroutConnected));
            OnPropertyChanged(nameof(IsGroutDisconnected));
            OnPropertyChanged(nameof(IsGroutWaiting));
            OnPropertyChanged(nameof(OffersMainPairing));
            OnPropertyChanged(nameof(OffersOtherPairing));
        }

        [RelayCommand]
        private void PairGrout()
        {
            GroutPairing?.OpenPairing();
            RefreshGroutStatus();
        }

        [RelayCommand]
        private void ConfirmGroutPairing()
        {
            GroutPairing?.ConfirmPairing();
            RefreshGroutStatus();
        }

        [RelayCommand]
        private void CancelGroutPairing()
        {
            GroutPairing?.CancelPairing();
            RefreshGroutStatus();
        }

        [RelayCommand]
        private void ForgetBrowser(string id)
        {
            GroutPairing?.Forget(id);
            RefreshGroutStatus();
        }

        [RelayCommand]
        private static void OpenGrout()
        {
            TryOpenUrl(HubSettingsLayout.GroutStoreUrl);
        }
    }
}
