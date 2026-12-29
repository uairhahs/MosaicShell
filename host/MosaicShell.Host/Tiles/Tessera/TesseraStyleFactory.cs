using Avalonia.Controls;
using MosaicShell.Core.Services;
using MosaicShell.Core.Styles;

namespace MosaicShell.Host.Tiles.Tessera
{
    public static class TesseraStyleFactory
    {
        public static Control Create(
            string styleId,
            TesseraFlyoutViewModel vm,
            string? accentColor,
            ISystemAccent systemAccent,
            bool embeddedPreview = false,
            bool sessionAlreadyShowing = false)
        {
            TesseraPalette.ApplyAccentFromSettings(accentColor, systemAccent);
            TesseraLiveHost host = new() { IsEmbeddedPreview = embeddedPreview };
            TesseraLiveAmbient.Current = host.Bindings;
            if (embeddedPreview)
            {
                TesseraGlass.EmbeddedPreviewBuild = true;
            }

            using IDisposable revealCtx = TesseraRevealBuildContext.Begin(embeddedPreview, vm.Ani, sessionAlreadyShowing);
            try
            {
                host.Content = CreateLayoutPanel(styleId, vm);
            }
            finally
            {
                TesseraLiveAmbient.Current = null;
                if (embeddedPreview)
                {
                    TesseraGlass.EmbeddedPreviewBuild = false;
                }
            }
            return host;
        }

        /// <summary>Fluent's player alone, without a card or an entrance (<see cref="TesseraPlayer"/>).</summary>
        internal static TesseraLiveHost CreatePlayer(TesseraFlyoutViewModel vm, ISystemAccent systemAccent)
        {
            TesseraPalette.ApplyAccentFromSettings(vm.Settings.AccentColor, systemAccent);
            TesseraLiveHost host = new();
            TesseraLiveAmbient.Current = host.Bindings;
            try
            {
                host.Content = TesseraMediaPanel.Create(vm, TesseraMediaMode.Fluent);
            }
            finally
            {
                TesseraLiveAmbient.Current = null;
            }

            return host;
        }

        internal static Control CreateLayoutPanel(string styleId, TesseraFlyoutViewModel vm)
        {
            return StyleIds.Normalize(styleId) switch
            {
                StyleIds.FluentSplit => TesseraLayouts.FluentSplit(vm),
                StyleIds.FluentTop or StyleIds.FluentTopShort or StyleIds.FluentTopSplit or StyleIds.FluentTopSplitShort =>
                    TesseraLayouts.FluentTop(vm),
                StyleIds.MaterialYou => TesseraLayouts.MaterialYou(vm),
                StyleIds.Meter or StyleIds.MeterWide or StyleIds.MeterSquare or StyleIds.MeterCircle => TesseraLayouts.Meter(vm),
                StyleIds.Gnome => TesseraLayouts.Gnome(vm),
                StyleIds.Radial => TesseraLayouts.Radial(vm),
                StyleIds.PlainText => TesseraLayouts.PlainText(vm),
                StyleIds.CoreUI => TesseraLayouts.CoreUI(vm),
                _ => TesseraLayouts.Fluent(vm),
            };
        }
    }
}
