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
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The main volume and a level for each app that plays, in one of <see cref="MixdeckLook"/>'s styles.</summary>
    public sealed class MixdeckTileView : CardTileView<MixdeckSettings>
    {
        /// <summary>How many apps show before the rest scroll.</summary>
        private const int Columns = 7;
        private const int Rows = 9;

        private readonly IAppAudioService _apps;
        private readonly IAudioService _main;
        private readonly ISystemAccent _accent;
        private readonly EventHandler _onChanged;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };

        // Made again by Draw.
        private readonly List<Channel> _channels = [];
        private Channel? _mainChannel;
        private IReadOnlyList<AppAudioSession> _sessions = [];
        private CardInk _ink;

        public MixdeckTileView(IAppAudioService apps, IAudioService main, ISystemAccent accent)
            : base(ModuleIds.Mixdeck)
        {
            (_apps, _main, _accent) = (apps, main, accent);
            _ink = CardInk.For(accent, Settings.Light);
            _onChanged = (_, _) => Dispatcher.UIThread.Post(Refresh);
            _timer.Tick += (_, _) => Refresh();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _sessions = [.. _apps.GetSessions()];
            base.OnAttachedToVisualTree(e);
            _apps.SessionsChanged += _onChanged;
            _main.Changed += _onChanged;
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            _apps.SessionsChanged -= _onChanged;
            _main.Changed -= _onChanged;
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
            _ink = CardInk.For(_accent, Settings.Light);
            _channels.Clear();
            Control drawing = Settings.Style switch
            {
                MixdeckLook.Lines => Lines(),
                MixdeckLook.Fluent => Fluent(),
                _ => Faders(),
            };
            Update();
            return new Border
            {
                Background = Settings.Light ? CardInk.LightCard : Brushes.Transparent,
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
                this, line, app.DisplayName, new AppMark(app, Settings.ColourIcons, _ink), level => _apps.SetVolume(app.Id, level), muted => _apps.SetMuted(app.Id, muted));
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

            all.Children.Add(Scrolling(apps, _sessions.Count > Columns, new Size(62 * (Columns - 0.5), double.PositiveInfinity)));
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
            all.Children.Add(Scrolling(rows, _sessions.Count > Rows, new Size(double.PositiveInfinity, height * (Rows - 0.5))));
            return all;
        }

        private TextBlock Silence()
        {
            TextBlock text = CardInk.Write(14, _ink.Quiet, text: "Nothing is playing sound");
            text.VerticalAlignment = VerticalAlignment.Center;
            return text;
        }

        private static Control Scrolling(StackPanel channels, bool scrolls, Size room)
        {
            if (!scrolls)
            {
                return channels;
            }

            bool sideways = channels.Orientation == Orientation.Horizontal;
            // Room for the scroll bar, which lies over the content.
            channels.Margin = sideways ? new Thickness(0, 0, 0, 14) : new Thickness(0, 0, 16, 0);
            ScrollViewer view = new()
            {
                MaxWidth = room.Width,
                MaxHeight = room.Height,
                HorizontalScrollBarVisibility = sideways ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = sideways ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
                Content = channels,
            };
            if (sideways)
            {
                view.AddHandler(PointerWheelChangedEvent, (_, e) =>
                {
                    view.Offset -= new Vector((e.Delta.X + e.Delta.Y) * 62, 0);
                    e.Handled = true;
                });
            }

            return view;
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

    /// <summary>An app's mark: the first letter of its name on a small tile.</summary>
    internal sealed class AppMark : Border
    {
        private const double Side = 24;
        private static readonly Color[] Colours =
        [
            Color.FromRgb(0x3F, 0x7D, 0xDB), Color.FromRgb(0xC9, 0x50, 0x3F), Color.FromRgb(0x5B, 0x8C, 0x3E),
            Color.FromRgb(0x7A, 0x5B, 0xD0), Color.FromRgb(0xC4, 0x8A, 0x1F), Color.FromRgb(0x2F, 0x8F, 0x8A),
        ];

        public AppMark(AppAudioSession app, bool colour, CardInk ink)
        {
            (Width, Height, CornerRadius) = (Side, Side, new CornerRadius(7));
            // The same colour each time, which a string's own hash is not.
            Background = colour ? new SolidColorBrush(Colours[app.DisplayName.Sum(c => c) % Colours.Length]) : ink.Rest;
            TextBlock letter = CardInk.Write(13, colour ? Brushes.White : ink.Text, FontWeight.SemiBold, app.DisplayName.Trim() is { Length: > 0 } name ? name[..1].ToUpperInvariant() : "?");
            (letter.HorizontalAlignment, letter.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            Child = letter;
        }
    }
}
