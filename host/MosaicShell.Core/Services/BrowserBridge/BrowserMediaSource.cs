namespace MosaicShell.Core.Services.BrowserBridge
{
    /// <summary>
    /// The browser source fed by the MosaicShell extension: presents the tab the extension reports as the player the
    /// flyout shows, fetches its cover in the background, and turns like and dislike into commands for the extension.
    /// </summary>
    public sealed class BrowserMediaSource : IBrowserMediaSource, IBrowserPlayerList, IBrowserConnectionStatus, IBrowserPairingSource
    {
        private readonly BrowserSessionHub _hub;
        private readonly BrowserArtworkFetcher _fetcher;
        private readonly Func<string?> _smtcTitle;
        private readonly Func<string?> _smtcAppId;
        private readonly IDisposable[] _owned;

        /// <summary>
        /// <paramref name="smtcTitle"/> is the title Windows currently reports; when several tabs play, the one that
        /// matches it is shown. <paramref name="smtcAppId"/> is Windows' current app id; a web app's site ranks its tab
        /// first. Anything in <paramref name="owned"/> is disposed with the source.
        /// </summary>
        public BrowserMediaSource(
            BrowserSessionHub hub, BrowserArtworkFetcher fetcher, Func<string?> smtcTitle, Func<string?> smtcAppId, params IDisposable[] owned)
        {
            _hub = hub;
            _fetcher = fetcher;
            _smtcTitle = smtcTitle;
            _smtcAppId = smtcAppId;
            _owned = owned;
            _hub.Changed += OnChanged;
            _fetcher.Fetched += OnChanged;
        }

        public BrowserPlayerSnapshot? Active
        {
            get
            {
                BrowserSessionEntry? entry = SelectEntry();
                return entry is null ? null : ToSnapshot(entry.Report, CoverFor(entry.Report));
            }
        }

        public event EventHandler? Changed;

        public int BrowserConnections => _hub.ConnectionCount;

        /// <summary>Set for a copy Grout reaches over the local connection.</summary>
        public IBrowserPairing? Pairing => _owned.OfType<IBrowserPairing>().FirstOrDefault();

        /// <summary>Every tab worth showing, each keyed by its connection and tab (<see cref="PlayerKey"/>).</summary>
        public IReadOnlyList<BrowserTabPlayer> Players =>
            [.. _hub.ShownSessions.Select(e => new BrowserTabPlayer(PlayerKey(e.ConnectionId, e.Report.TabId), ToSnapshot(e.Report, CoverFor(e.Report))))];

        /// <summary>A tab's key: letters, digits and underscores, starting with a letter, so it can end a D-Bus name.</summary>
        public static string PlayerKey(int connectionId, int tabId)
        {
            string tab = tabId < 0 ? "m" + (-(long)tabId) : tabId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return "c" + connectionId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_t" + tab;
        }

        /// <summary>
        /// The source, its pipe and its artwork cache, listening for the extension's relay. With
        /// <paramref name="vault"/>, also for a paired Grout over the local connection; the pipe stays for a browser that
        /// still has a Setup copy's registration, whose relay would otherwise wait in silence.
        /// </summary>
        public static BrowserMediaSource Create(Func<string?> smtcTitle, Func<string?> smtcAppId, IPairingVault? vault = null)
        {
            BrowserSessionHub hub = new(TimeProvider.System);
            BrowserArtworkFetcher fetcher = new();
            BrowserPipeServer server = new(BrowserPipeServer.PipeNameForCurrentUser(), hub, BrowserSessionHub.DefaultMaxConnections + 1);
            server.Start();
            if (vault is null)
            {
                return new BrowserMediaSource(hub, fetcher, smtcTitle, smtcAppId, server, fetcher);
            }

            BrowserLoopbackServer loopback = new(
                hub,
                new BrowserPairings(vault),
                TimeProvider.System,
#if WINDOWS
                isOurs: WindowsLoopbackPeer.IsInThisSession);
#else
                isOurs: null);
#endif
            loopback.Start();
            return new BrowserMediaSource(hub, fetcher, smtcTitle, smtcAppId, loopback, server, fetcher);
        }

        private BrowserSessionEntry? SelectEntry()
        {
            return _hub.Select(_smtcTitle(), BrowserSessionPolicy.SiteNameOfApp(_smtcAppId()));
        }

        public Task SetLikedAsync(bool liked)
        {
            return Send(liked ? BrowserCommandAction.Like : BrowserCommandAction.Clear);
        }

        public Task SetDislikedAsync(bool disliked)
        {
            return Send(disliked ? BrowserCommandAction.Dislike : BrowserCommandAction.Clear);
        }

        /// <summary>Not offered: no player declares the capability, so the composite never asks.</summary>
        public Task ToggleShuffleAsync()
        {
            return Task.CompletedTask;
        }

        /// <summary>Not offered: no player declares the capability, so the composite never asks.</summary>
        public Task ToggleRepeatAsync()
        {
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _hub.Changed -= OnChanged;
            _fetcher.Fetched -= OnChanged;
            foreach (IDisposable owned in _owned)
            {
                owned.Dispose();
            }
        }

        /// <summary>The player as the flyout sees it. Position and duration stay zero: Windows supplies the timeline.</summary>
        internal static BrowserPlayerSnapshot ToSnapshot(BrowserSessionReport report, byte[]? cover)
        {
            return new BrowserPlayerSnapshot
            {
                Name = BrowserSiteNames.FromOrigin(report.Origin),
                Title = report.Title,
                Artist = report.Artist,
                Album = report.Album,
                State = report.PlaybackState,
                CoverPng = cover,
                Rating = report.Rating,
                Capabilities = report.Capabilities,
            };
        }

        /// <summary>The cached cover, or null while it downloads; asks for the download when it is not cached.</summary>
        private byte[]? CoverFor(BrowserSessionReport report)
        {
            if (BrowserArtworkPolicy.Choose(report.Artwork) is not { } artwork)
            {
                return null;
            }

            byte[]? cached = _fetcher.TryGet(artwork.Src);
            if (cached is null)
            {
                _fetcher.Request(artwork.Src);
            }

            return cached;
        }

        private Task Send(BrowserCommandAction action)
        {
            if (SelectEntry() is { } entry)
            {
                _ = _hub.SendCommand(entry, action);
            }

            return Task.CompletedTask;
        }

        private void OnChanged(object? sender, EventArgs e)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
