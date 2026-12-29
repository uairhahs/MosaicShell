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

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The quick settings: separate cards at the top right of the dimmed screen, under the time.</summary>
    public sealed class SubstrateTileView : CardTileView<SubstrateSettings>, IScreenTile, IConfigurableTile, IModuleLinks
    {
        private const double Wide = 340;
        private const double PlayerTall = 146;
        private const double CoverWide = 176;

        private readonly IAudioService _audio;
        private readonly IBrightnessService _brightness;
        private readonly IMediaSessionService _media;
        private readonly ISystemAccent _accent;
        private readonly TimeProvider _clock;
        private readonly Func<string, bool> _isInstalled;
        private readonly EventHandler _onChanged;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly PlayerButtons _buttons;
        private readonly CoverArt _art = new();

        // Made again by Draw.
        private CardInk _ink;
        private IBrush _card = Brushes.Transparent;
        private TextBlock _time = new();
        private TextBlock _date = new();
        private RoundButton? _mute;
        private FillBar? _volume;
        private FillBar? _brightnessBar;
        private TextBlock _title = new();
        private TextBlock _artist = new();
        private Border _cover = new();
        private ShareLine _progress = new();
        private Control _playing = new Panel();
        private Control _idle = new Panel();

        public SubstrateTileView(IAudioService audio, IBrightnessService brightness, IMediaSessionService media, ISystemAccent accent, TimeProvider clock, Func<string, bool> isInstalled)
            : base(ModuleIds.Substrate)
        {
            (_audio, _brightness, _media, _accent, _clock, _isInstalled) = (audio, brightness, media, accent, clock, isInstalled);
            _ink = CardInk.For(accent, Settings.Light);
            _buttons = new PlayerButtons(media);
            _onChanged = (_, _) => Dispatcher.UIThread.Post(Update);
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
            _audio.Changed += _onChanged;
            _media.Changed += _onChanged;
            _media.ProgressChanged += _onChanged;
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            _audio.Changed -= _onChanged;
            _media.Changed -= _onChanged;
            _media.ProgressChanged -= _onChanged;
            base.OnDetachedFromVisualTree(e);
        }

        protected override Control Draw()
        {
            _ink = CardInk.For(_accent, Settings.Light);
            _card = Settings.Light ? CardInk.LightCard : CardInk.DarkCard;
            StackPanel all = new() { Width = Wide, Spacing = 10, Children = { Head(), Card(Buttons(), 14) } };
            _volume = new FillBar("Volume", Settings.Corner, _card, _ink, level =>
            {
                _audio.MasterVolume = level;
                Update();
            });
            all.Children.Add(_volume);
            _brightnessBar = null;
            if (_brightness.IsSupported)
            {
                _brightnessBar = new FillBar("Brightness", Settings.Corner, _card, _ink, level =>
                {
                    _brightness.Brightness = level;
                    ShowBrightness(level);
                });
                ShowBrightness(_brightness.Brightness);
                all.Children.Add(_brightnessBar);
            }

            _playing = Player();
            MaterialIcon note = Symbol(MaterialIconKind.MusicNote, 22, _ink.Quiet);
            _idle = Card(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { note, CardInk.Write(14, _ink.Quiet, text: "Nothing playing") } }, 18);
            all.Children.Add(new Panel { Children = { _playing, _idle } });
            Tell();
            Update();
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
                    _audio.IsMuted = !_audio.IsMuted;
                    Update();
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

        private Border Player()
        {
            _title = CardInk.Write(18, _ink.Text, FontWeight.SemiBold);
            _artist = CardInk.Write(13, _ink.Quiet);
            _progress = new ShareLine { Rest = _ink.Rest, Margin = new Thickness(0, 13, 0, 0) };
            _cover = new Border
            {
                Width = CoverWide,
                HorizontalAlignment = HorizontalAlignment.Right,
                // The cover fades into the card, under the words.
                OpacityMask = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 0.75) },
                },
            };
            StackPanel controls = new() { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(-8, 0, 0, 0) };
            foreach (PhonoButton button in new[] { _buttons.Like, _buttons.Dislike, _buttons.Previous, _buttons.Play, _buttons.Next })
            {
                _ = (button.Parent as Panel)?.Children.Remove(button);
                button.Resize(new Size(36, 36), button == _buttons.Play ? 28 : button == _buttons.Like || button == _buttons.Dislike ? 20 : 24);
                controls.Children.Add(button);
            }

            // Short of the cover, which would make small text hard to read.
            StackPanel names = new() { Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Children = { _title, _artist } };
            foreach (Control part in new Control[] { _title, _artist, _cover })
            {
                OpenAppOnClick.Attach(part, _media);
            }

            StackPanel lower = new() { Width = 190, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Children = { controls, _progress } };
            return new Border
            {
                Height = PlayerTall,
                CornerRadius = new CornerRadius(Settings.Corner),
                ClipToBounds = true,
                Background = _card,
                Child = new Panel { Children = { _cover, new Panel { Margin = new Thickness(18), Children = { names, lower } } } },
            };
        }

        private void Tell()
        {
            DateTime now = _clock.GetLocalNow().DateTime;
            _time.Text = now.ToString("t", CultureInfo.CurrentCulture);
            _date.Text = now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
        }

        private void ShowBrightness(double level)
        {
            _brightnessBar?.Show(level, "Brightness", MaterialIconKind.WhiteBalanceSunny, off: false);
        }

        private void Update()
        {
            bool muted = _audio.IsMuted;
            _mute?.Light(muted);
            _volume?.Show(_audio.MasterVolume, muted ? "Muted" : "Volume", muted ? MaterialIconKind.VolumeOff : MaterialIconKind.VolumeHigh, muted);

            MediaSessionInfo? now = _media.Current is { Title.Length: > 0 } playing ? playing : null;
            (_playing.IsVisible, _idle.IsVisible) = (now is not null, now is null);
            _title.Text = now?.Title;
            _artist.Text = now?.Artist;
            _ = _art.Take(now?.ThumbnailPng, () => _cover.Background = null);
            _cover.Background ??= _art.Picture is { } picture ? new ImageBrush(picture) { Stretch = Stretch.UniformToFill } : null;
            _buttons.Show(now, _ink.Accent, _ink.Text, _ink.Text);
            _progress.IsVisible = now?.DurationSeconds > 0;
            _progress.Show(now?.DurationSeconds > 0 ? Math.Clamp(now.PositionSeconds / now.DurationSeconds, 0, 1) : 0, _ink.Text);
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
