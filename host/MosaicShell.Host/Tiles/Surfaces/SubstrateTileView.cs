using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The quick settings: separate cards at the top right of the dimmed screen, under the time.</summary>
    public sealed class SubstrateTileView : CardTileView<SubstrateSettings>, IScreenTile, IConfigurableTile, IModuleLinks
    {
        private const double Wide = 340;

        private readonly HostServices _services;
        private readonly Func<string, bool> _isInstalled;
        private readonly EventHandler _onVolume;
        private readonly EventHandler _onBrightness;
        private readonly EventHandler _onMedia;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

        // Made again by Draw.
        private CardInk _ink;
        private IBrush _card = Brushes.Transparent;
        private TextBlock _time = new();
        private TextBlock _date = new();
        private RoundButton? _mute;
        private FillBar? _volume;
        private FillBar? _brightnessBar;
        private Control _playing = new Panel();
        private Control _idle = new Panel();

        public SubstrateTileView(HostServices services, Func<string, bool> isInstalled)
            : base(ModuleIds.Substrate)
        {
            (_services, _isInstalled) = (services, isInstalled);
            _ink = CardInk.For(services.Accent, Settings.Light);
            _onVolume = (_, _) => Dispatcher.UIThread.Post(ShowVolume);
            _onBrightness = (_, _) => Dispatcher.UIThread.Post(ShowBrightness);
            _onMedia = (_, _) => Dispatcher.UIThread.Post(ShowMedia);
            _timer.Tick += (_, _) => Tell();
        }

        public ScreenLook? Look => new(AlignPreset.TopRight, 0.35, Settings.BlurDesktop);

        /// <summary>It always covers the screen.</summary>
        public event EventHandler? LookChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? ConfigureRequested;

        public event EventHandler<string>? ModuleRequested;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _services.Audio.Changed += _onVolume;
            _services.Audio.Adjusted += _onVolume;
            _services.Media.Changed += _onMedia;
            _services.BrightnessChanges.Changed += _onBrightness;
            _services.BrightnessChanges.Start();
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            _services.Audio.Changed -= _onVolume;
            _services.Audio.Adjusted -= _onVolume;
            _services.Media.Changed -= _onMedia;
            _services.BrightnessChanges.Changed -= _onBrightness;
            _services.BrightnessChanges.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        protected override Control Draw()
        {
            _ink = CardInk.For(_services.Accent, Settings.Light);
            _card = Settings.Light ? CardInk.LightCard : CardInk.DarkCard;
            StackPanel all = new() { Width = Wide, Spacing = 10, Children = { Head(), Card(Buttons(), 14) } };
            _brightnessBar = null;
            if (_services.Brightness.IsSupported)
            {
                _brightnessBar = new FillBar("Brightness", Settings.Corner, _card, _ink, level =>
                {
                    _services.Brightness.Brightness = level;
                    ShowBrightness(level);
                });
                all.Children.Add(_brightnessBar);
            }

            // Next to the player, whose sound it sets.
            _volume = new FillBar("Volume", Settings.Corner, _card, _ink, level =>
            {
                _services.Audio.MasterVolume = level;
                ShowVolume();
            });
            all.Children.Add(_volume);

            // Tessera's player is white on dark, so its card is dark among light ones too.
            _playing = new Border { CornerRadius = new CornerRadius(Settings.Corner), ClipToBounds = true, Background = CardInk.DarkCard, Child = new TesseraPlayer(_services) { HorizontalAlignment = HorizontalAlignment.Center } };
            MaterialIcon note = Symbol(MaterialIconKind.MusicNote, 22, _ink.Quiet);
            _idle = Card(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { note, CardInk.Write(14, _ink.Quiet, text: "Nothing playing") } }, 18);
            all.Children.Add(new Panel { Children = { _playing, _idle } });
            Tell();
            ShowBrightness();
            ShowVolume();
            ShowMedia();
            // The gaps between the cards belong to the tile too: a press there must not close it.
            return new Border { Background = Brushes.Transparent, Child = all };
        }

        private Grid Head()
        {
            _time = CardInk.Write(40, Brushes.White, FontWeight.Light);
            _time.LetterSpacing = -0.5;
            _date = CardInk.Write(14, Brushes.White);
            QuietButton gear = new(Symbol(MaterialIconKind.Cog, 22, Brushes.White), () => ConfigureRequested?.Invoke(this, EventArgs.Empty))
            {
                Padding = new Thickness(7),
                CornerRadius = new CornerRadius(18),
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            Name(gear, "Quick settings' own settings");
            Grid.SetColumn(gear, 1);
            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(6, 0, 0, 2),
                Children = { new StackPanel { Children = { _time, _date } }, gear },
            };
        }

        private UniformGrid Buttons()
        {
            UniformGrid row = new() { Rows = 1 };
            _mute = null;
            if (Settings.ShowMute)
            {
                _mute = new RoundButton("Mute", MaterialIconKind.VolumeOff, _ink, () =>
                {
                    _services.Audio.IsMuted = !_services.Audio.IsMuted;
                    ShowVolume();
                });
                row.Children.Add(_mute);
            }

            foreach ((string module, string name, MaterialIconKind symbol) in new[]
            {
                (ModuleIds.Mixdeck, "Mixer", MaterialIconKind.TuneVertical),
                (ModuleIds.Chord, "Apps", MaterialIconKind.ViewGridOutline),
                (ModuleIds.Slate, "Slate", MaterialIconKind.WeatherNight),
            })
            {
                if (_isInstalled(module))
                {
                    row.Children.Add(new RoundButton(name, symbol, _ink, () => ModuleRequested?.Invoke(this, module)));
                }
            }

            return row;
        }

        private void Tell()
        {
            DateTime now = _services.Clock.GetLocalNow().DateTime;
            _time.Text = now.ToString("t", CultureInfo.CurrentCulture);
            _date.Text = now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
        }

        private void ShowBrightness()
        {
            if (_brightnessBar is not null)
            {
                ShowBrightness(_services.Brightness.Brightness);
            }
        }

        private void ShowBrightness(double level)
        {
            _brightnessBar?.Show(level, "Brightness", MaterialIconKind.WhiteBalanceSunny, off: false);
        }

        private void ShowVolume()
        {
            bool muted = _services.Audio.IsMuted;
            _mute?.Light(muted);
            _volume?.Show(_services.Audio.MasterVolume, muted ? "Muted" : "Volume", muted ? MaterialIconKind.VolumeOff : MaterialIconKind.VolumeHigh, muted);
        }

        private void ShowMedia()
        {
            _playing.IsVisible = _services.Media.Current is { Title.Length: > 0 };
            _idle.IsVisible = !_playing.IsVisible;
        }

        private Border Card(Control content, double padding)
        {
            return new Border { Padding = new Thickness(padding), CornerRadius = new CornerRadius(Settings.Corner), Background = _card, Child = content };
        }

        private static MaterialIcon Symbol(MaterialIconKind kind, double size, IBrush colour)
        {
            return new MaterialIcon { Kind = kind, Width = size, Height = size, Foreground = colour };
        }

        private static void Name(Control button, string name)
        {
            AutomationProperties.SetName(button, name);
            ToolTip.SetTip(button, name);
        }

        /// <summary>A round button over its name, which lights up while what it does is on.</summary>
        private sealed class RoundButton : StackPanel
        {
            private const double Side = 48;
            private readonly QuietButton _button;
            private readonly MaterialIcon _icon;
            private readonly CardInk _ink;

            public RoundButton(string name, MaterialIconKind symbol, CardInk ink, Action press)
            {
                _ink = ink;
                Spacing = 7;
                _icon = Symbol(symbol, 21, ink.Text);
                (_icon.HorizontalAlignment, _icon.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
                _button = new QuietButton(_icon, press) { Width = Side, Height = Side, Padding = default, CornerRadius = new CornerRadius(Side / 2) };
                AutomationProperties.SetName(_button, name);
                TextBlock label = CardInk.Write(12, ink.Text, text: name);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                Children.AddRange([_button, label]);
                Light(false);
            }

            public void Light(bool on)
            {
                _button.Background = on ? _ink.Accent : _ink.Hair;
                _icon.Foreground = on ? CardInk.OnAccent : _ink.Text;
            }
        }
    }
}
