using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The main volume and a level for each app that plays, in one of <see cref="MixdeckLook"/>'s styles.</summary>
    public sealed class MixdeckTileView : CardTileView<MixdeckSettings>, IScreenTile
    {
        /// <summary>How many apps show before the rest scroll.</summary>
        private const int Columns = 7;
        private const int Rows = 9;

        private readonly IAppAudioService _apps;
        private readonly IAudioService _main;
        private readonly ISystemAccent _accent;
        private readonly IAppIcons _icons;
        private readonly EventHandler _onChanged;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };

        /// <summary>Whether it covers the screen, as its window knows it.</summary>
        private bool _covers;

        // Made again by Draw.
        private readonly List<Channel> _channels = [];
        private Channel? _mainChannel;
        private IReadOnlyList<AppAudioSession> _sessions = [];
        private CardInk _ink;

        public MixdeckTileView(IAppAudioService apps, IAudioService main, ISystemAccent accent, IAppIcons icons)
            : base(ModuleIds.Mixdeck)
        {
            (_apps, _main, _accent, _icons) = (apps, main, accent, icons);
            _ink = CardInk.For(accent, Settings.Light);
            _covers = Look is not null;
            _onChanged = (_, _) => Dispatcher.UIThread.Post(Refresh);
            _timer.Tick += (_, _) => Refresh();
        }

        public ScreenLook? Look => Settings.Style == MixdeckLook.FullScreen ? new(AlignPreset.Center, 0.72, Blur: true) : null;

        public event EventHandler? LookChanged;

        protected override void OnReloaded()
        {
            if (_covers != Look is not null)
            {
                _covers = !_covers;
                LookChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _sessions = [.. _apps.GetSessions()];
            base.OnAttachedToVisualTree(e);
            _apps.SessionsChanged += _onChanged;
            _main.Changed += _onChanged;
            _main.Adjusted += _onChanged;
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            _apps.SessionsChanged -= _onChanged;
            _main.Changed -= _onChanged;
            _main.Adjusted -= _onChanged;
            base.OnDetachedFromVisualTree(e);
        }

        /// <summary>The apps come and go, so the drawing is made again for a new list. A level only moves its handle, which may be held.</summary>
        private void Refresh()
        {
            IReadOnlyList<AppAudioSession> before = _sessions;
            _sessions = [.. _apps.GetSessions()];
            if (_sessions.Select(s => (s.Id, s.DisplayName)).SequenceEqual(before.Select(s => (s.Id, s.DisplayName))))
            {
                Update();
            }
            else
            {
                Redraw();
            }
        }

        private void Update()
        {
            _mainChannel?.Show(_main.MasterVolume, _main.IsMuted);
            foreach ((Channel channel, AppAudioSession session) in _channels.Zip(_sessions))
            {
                channel.Show(session.Volume, session.IsMuted);
            }
        }

        protected override Control Draw()
        {
            bool fullScreen = Settings.Style == MixdeckLook.FullScreen;
            bool light = Settings.Light && !fullScreen;
            _ink = CardInk.For(_accent, light);
            _ink = fullScreen ? _ink with { Accent = _ink.Text } : _ink;
            _channels.Clear();
            Control drawing = Settings.Style switch
            {
                MixdeckLook.Lines => Lines(),
                MixdeckLook.Fluent => Fluent(),
                MixdeckLook.FullScreen => FullScreen(),
                _ => Faders(),
            };
            Update();
            return new Border
            {
                Background = light ? CardInk.LightCard : Brushes.Transparent,
                CornerRadius = new CornerRadius(Settings.Corner),
                Child = drawing,
            };
        }

        private Channel MainChannel(LevelLine line)
        {
            return _mainChannel = new Channel(this, line, "Volume", null, level => _main.MasterVolume = level, muted => _main.IsMuted = muted);
        }

        private Channel AppChannel(LevelLine line, AppAudioSession app)
        {
            Channel channel = new(
                this, line, app.DisplayName, new AppMark(app.DisplayName, 24, Settings.ColourIcons, _ink, _icons, app.IconSource), level => _apps.SetVolume(app.Id, level), muted => _apps.SetMuted(app.Id, muted));
            _channels.Add(channel);
            return channel;
        }

        private StackPanel Faders()
        {
            const double Length = 176;
            static StackPanel Fader(Channel channel, double width)
            {
                (channel.Line.Width, channel.Line.Height) = (28, Length);
                channel.Line.Margin = new Thickness(0, 10, 0, 14);
                Panel top = new() { Height = 18, Children = { channel.Figure, channel.MutedMark } };
                channel.Name.TextAlignment = TextAlignment.Center;
                (channel.Name.FontSize, channel.Name.Width, channel.Name.Margin) = (12, width - 4, new Thickness(0, 6, 0, 0));
                return new StackPanel { Width = width, Children = { top, channel.Line, channel.Mute, channel.Name } };
            }

            StackPanel all = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 22, 20, 20) };
            Channel main = MainChannel(new LevelLine(Orientation.Vertical, 4, new Size(8, 26)) { Rest = _ink.Rest });
            main.Figure.FontWeight = FontWeight.Medium;
            main.Figure.Foreground = _ink.Text;
            all.Children.Add(Fader(main, 62));
            all.Children.Add(new Border { Width = 1, Margin = new Thickness(12, 32, 12, 0), Background = _ink.Hair });
            if (_sessions.Count == 0)
            {
                TextBlock quiet = Silence();
                quiet.Margin = new Thickness(24, 0);
                all.Children.Add(quiet);
                return all;
            }

            StackPanel apps = new() { Orientation = Orientation.Horizontal };
            foreach (AppAudioSession app in _sessions)
            {
                apps.Children.Add(Fader(AppChannel(new LevelLine(Orientation.Vertical, 2, new Size(8, 20)) { Rest = _ink.Rest }, app), 62));
            }

            all.Children.Add(_sessions.Count > Columns ? CardScroll.Limit(apps, Orientation.Horizontal, 62 * (Columns - 0.5), 62) : apps);
            return all;
        }

        private StackPanel Lines()
        {
            Channel main = MainChannel(new LevelLine(Orientation.Horizontal, 3, new Size(14, 14)) { Rest = _ink.Rest, Height = 22 });
            (main.Figure.FontSize, main.Figure.FontWeight, main.Figure.LetterSpacing, main.Figure.Foreground) = (40, FontWeight.Light, -1, _ink.Text);
            main.HideFigureWhenMuted = false;
            (main.Figure.HorizontalAlignment, main.Name.VerticalAlignment) = (HorizontalAlignment.Right, VerticalAlignment.Bottom);
            (main.Name.FontSize, main.Name.Margin) = (14, new Thickness(0, 0, 0, 9));
            (main.Mute.HorizontalAlignment, main.Mute.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Bottom);
            Grid head = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Children = { main.Mute, main.Name, main.Figure } };
            main.Mute.Margin = new Thickness(-4, 0, 6, 3);
            Grid.SetColumn(main.Name, 1);
            Grid.SetColumn(main.Figure, 2);
            StackPanel rows = new();
            foreach (AppAudioSession app in _sessions)
            {
                rows.Children.Add(Row(AppChannel(new LevelLine(Orientation.Horizontal, 2, new Size(10, 10)) { Rest = _ink.Rest }, app), 42, 14));
            }

            return Stacked(300, new Thickness(24, 18, 24, 12), [head, main.Line], rows);
        }

        private StackPanel Fluent()
        {
            LevelLine Line()
            {
                return new LevelLine(Orientation.Horizontal, 2, new Size(5, 18)) { Rest = _ink.Rest };
            }

            StackPanel rows = new();
            foreach (AppAudioSession app in _sessions)
            {
                rows.Children.Add(Row(AppChannel(Line(), app), 44, 15));
            }

            return Stacked(368, new Thickness(24, 14), [Row(MainChannel(Line()), 44, 15)], rows);
        }

        /// <summary>White lines straight on the dimmed screen.</summary>
        private StackPanel FullScreen()
        {
            const double Tall = 56;
            LevelLine Line()
            {
                return new LevelLine(Orientation.Horizontal, 2, new Size(12, 12)) { Rest = _ink.Rest };
            }

            StackPanel rows = new();
            foreach (AppAudioSession app in _sessions)
            {
                rows.Children.Add(Row(AppChannel(Line(), app), Tall, 15));
            }

            StackPanel all = new() { Width = 460, Children = { Row(MainChannel(Line()), Tall, 15) } };
            all.Children.Add(_sessions.Count > Rows ? CardScroll.Limit(rows, Orientation.Vertical, Tall * (Rows - 0.5), Tall) : rows);
            return all;
        }

        private Grid Row(Channel channel, double height, double text)
        {
            channel.Name.FontSize = channel.Figure.FontSize = text;
            channel.Name.Foreground = _ink.Text;
            channel.Line.Height = 26;
            Panel figure = new() { Children = { channel.Figure, channel.MutedMark } };
            channel.Figure.HorizontalAlignment = channel.MutedMark.HorizontalAlignment = HorizontalAlignment.Right;
            Control[] parts = [channel.Mute, channel.Name, channel.Line, figure];
            Grid row = new() { Height = height, ColumnDefinitions = new ColumnDefinitions("28,92,*,34"), ColumnSpacing = 8 };
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(parts[i], i);
                row.Children.Add(parts[i]);
            }

            return row;
        }

        private StackPanel Stacked(double width, Thickness margin, Control[] head, StackPanel rows)
        {
            Border rule = _ink.Line();
            rule.Margin = new Thickness(0, 12, 0, 8);
            if (_sessions.Count == 0)
            {
                TextBlock quiet = Silence();
                quiet.Margin = new Thickness(0, 8);
                rows.Children.Add(quiet);
            }

            double height = _sessions.Count == 0 ? 0 : ((Control)rows.Children[0]).Height;
            StackPanel all = new() { Width = width, Margin = margin };
            all.Children.AddRange(head);
            all.Children.Add(rule);
            all.Children.Add(_sessions.Count > Rows ? CardScroll.Limit(rows, Orientation.Vertical, height * (Rows - 0.5), height) : rows);
            return all;
        }

        private TextBlock Silence()
        {
            TextBlock text = CardInk.Write(14, _ink.Quiet, text: "Nothing is playing sound");
            text.VerticalAlignment = VerticalAlignment.Center;
            return text;
        }

        /// <summary>The parts of one volume, which each style puts in its own place.</summary>
        private sealed class Channel
        {
            private readonly CardInk _ink;
            private readonly bool _isMain;
            private readonly MaterialIcon? _speaker;
            private readonly string _name;
            private bool _muted;

            public Channel(MixdeckTileView owner, LevelLine line, string name, AppMark? mark, Action<double> level, Action<bool> mute)
            {
                (_ink, _name, _isMain, Line) = (owner._ink, name, mark is null, line);
                Name = CardInk.Write(13, _ink.Quiet, text: name);
                ToolTip.SetTip(Name, name);
                Figure = CardInk.Write(13, _ink.Quiet);
                Figure.HorizontalAlignment = HorizontalAlignment.Center;
                MutedMark = Symbol(MaterialIconKind.VolumeOff, 16, _ink.Quiet);
                _speaker = _isMain ? Symbol(MaterialIconKind.VolumeHigh, 22, _ink.Text) : null;
                Mute = new QuietButton((Control?)_speaker ?? mark!, () =>
                {
                    mute(!_muted);
                    Show(Line.Value, !_muted);
                });
                Line.Moved += chosen =>
                {
                    level(chosen);
                    Show(chosen, _muted);
                };
                AutomationProperties.SetName(Line, _isMain ? "Volume" : name + " volume");
            }

            public LevelLine Line { get; }

            public TextBlock Name { get; }

            public TextBlock Figure { get; }

            public MaterialIcon MutedMark { get; }

            public Button Mute { get; }

            public bool HideFigureWhenMuted { get; set; } = true;

            public void Show(double level, bool muted)
            {
                _muted = muted;
                Line.Show(level, muted ? _ink.Rest : _isMain || Line.Orientation == Orientation.Horizontal ? _ink.Accent : _ink.Quiet, muted ? _ink.Quiet : _ink.Text);
                Figure.Text = Math.Round(Line.Value * 100).ToString(CultureInfo.CurrentCulture);
                Figure.IsVisible = !(muted && HideFigureWhenMuted);
                Figure.Opacity = muted ? 0.6 : 1;
                MutedMark.IsVisible = muted;
                _ = _speaker?.Kind = muted ? MaterialIconKind.VolumeOff : MaterialIconKind.VolumeHigh;
                Mute.Opacity = muted && !_isMain ? 0.4 : 1;
                string action = (muted ? "Unmute " : "Mute ") + (_isMain ? "everything" : _name);
                AutomationProperties.SetName(Mute, action);
                ToolTip.SetTip(Mute, action);
            }

            private static MaterialIcon Symbol(MaterialIconKind kind, double size, IBrush colour)
            {
                return new MaterialIcon { Kind = kind, Width = size, Height = size, Foreground = colour };
            }
        }
    }
}
