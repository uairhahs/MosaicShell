using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;
using MosaicShell.Host.Theming;

namespace MosaicShell.Host.Tiles.Surfaces
{
    internal static class WidgetChrome
    {
        public static IBrush Brush(string hex)
        {
            return new SolidColorBrush(Color.Parse(hex));
        }
    }

    public sealed class TesseraTileView : UserControl
    {
        private readonly IAudioService _audio;
        private readonly IBrightnessService _brightness;
        private readonly Slider _vol;
        private readonly Slider _bright;
        private readonly TextBlock _media;
        private bool _suppress;

        public TesseraTileView(IAudioService audio, IBrightnessService brightness, IMediaSessionService media)
        {
            _audio = audio;
            _brightness = brightness;
            _vol = new Slider { Minimum = 0, Maximum = 1, Value = audio.MasterVolume, Width = 260 };
            _bright = new Slider
            {
                Minimum = 0,
                Maximum = 1,
                Value = brightness.IsSupported ? brightness.Brightness : 0.5,
                Width = 260,
                IsEnabled = brightness.IsSupported
            };
            _media = new TextBlock
            {
                Text = media.Current?.Title ?? "No media",
                FontSize = 12,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextSecondary)
            };
            _vol.PropertyChanged += (_, e) =>
            {
                if (_suppress || e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty)
                {
                    return;
                }

                _audio.MasterVolume = _vol.Value;
            };
            _bright.PropertyChanged += (_, e) =>
            {
                if (_suppress || e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty)
                {
                    return;
                }

                if (_brightness.IsSupported)
                {
                    _brightness.Brightness = _bright.Value;
                }
            };
            _audio.Changed += OnAudio;
            media.Changed += (_, _) =>
                Dispatcher.UIThread.Post(() => _media.Text = media.Current?.Title ?? "No media");

            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    Labeled("Volume", _vol),
                    Labeled(_brightness.IsSupported ? "Brightness" : "Brightness (unsupported)", _bright),
                    _media,
                    MuteButton()
                }
            };
            DetachedFromVisualTree += (_, _) => _audio.Changed -= OnAudio;
        }

        private void OnAudio(object? s, EventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
        {
            _suppress = true;
            _vol.Value = _audio.MasterVolume;
            _suppress = false;
        });
        }

        private Button MuteButton()
        {
            Button b = new()
            {
                Content = _audio.IsMuted ? "Unmute" : "Mute",
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 6)
            };
            b.Click += (_, _) =>
            {
                _audio.IsMuted = !_audio.IsMuted;
                b.Content = _audio.IsMuted ? "Unmute" : "Mute";
            };
            return b;
        }

        private static StackPanel Labeled(string label, Control c)
        {
            return new()
            {
                Spacing = 4,
                Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = ThemeTokens.Brush(ThemeTokens.TextSecondary) },
                c
            }
            };
        }
    }

    public sealed class GenericTileView : UserControl
    {
        public GenericTileView(ModuleInfo info)
        {
            Content = new TextBlock
            {
                Text = $"{info.DisplayName}\n{info.Description}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextPrimary)
            };
        }
    }
}
