using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;
using MosaicShell.Core.Styles;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>
    /// The player of Tessera's Fluent flyout as a part for another tile, with Tessera's own settings: the cover's side, the
    /// progress and the accent. It paints no card, and its words and symbols are white.
    /// </summary>
    internal sealed class TesseraPlayer : ContentControl
    {
        // It stays until its tile goes, unlike a flyout.
        private static readonly FlyoutRequest Request = new(ModuleIds.Tessera, FlyoutKinds.Media, StyleIds.Fluent, AutoDismissMs: 0);

        private readonly HostServices _services;
        private readonly EventHandler _onChanged;
        private (string? Title, string? Artist, bool Dislike)? _shown;

        public TesseraPlayer(HostServices services)
        {
            _services = services;
            _onChanged = (_, _) => Dispatcher.UIThread.Post(Update);
            Update();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _services.Media.Changed += _onChanged;
            _services.Media.ProgressChanged += _onChanged;
            Update();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _services.Media.Changed -= _onChanged;
            _services.Media.ProgressChanged -= _onChanged;
            base.OnDetachedFromVisualTree(e);
        }

        private void Update()
        {
            MediaSessionInfo? now = _services.Media.Current;
            // A new track is drawn again, so it never keeps the last one's cover or buttons.
            (string?, string?, bool) track = (now?.Title, now?.Artist, now?.Capabilities.HasFlag(BrowserMediaCapabilities.Dislike) == true);
            if (_shown != track)
            {
                _shown = track;
                Content = TesseraStyleFactory.CreatePlayer(TesseraFlyoutViewModel.FromRequest(_services, Request), _services.Accent);
            }

            (Content as TesseraLiveHost)?.ApplyLive(_services, Request);
        }
    }
}
