using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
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

    public sealed class ChordTileView : UserControl
    {
        private readonly TextBox _box = new() { PlaceholderText = "Type to launch… (Enter)" };
        private readonly ChordSettings _settings;
        private readonly StackPanel _actions = new() { Spacing = 4 };
        private readonly Border _shell;

        public ChordTileView()
        {
            _settings = ModuleSettingsStore.Load("Chord", () => new ChordSettings());
            _box.KeyUp += (_, e) =>
            {
                if (e.Key != Avalonia.Input.Key.Enter)
                {
                    return;
                }

                string q = (_box.Text ?? "").Trim();
                ChordAction? match = _settings.Actions.FirstOrDefault(a =>
                    a.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
                string target = match?.Target ?? q;
                _ = AppLauncher.TryLaunch(target);
            };
            _box.TextChanged += (_, _) => HighlightMatches(_box.Text ?? "");

            foreach (ChordAction a in _settings.Actions)
            {
                _actions.Children.Add(ActionButton(a));
            }

            if (_actions.Children.Count == 0)
            {
                _actions.Children.Add(new TextBlock
                {
                    Text = "No actions configured - add ChordSettings.Actions or type a path.",
                    Foreground = ThemeTokens.Brush(ThemeTokens.TextTertiary),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                });
            }

            StackPanel inner = new()
            {
                Spacing = 10,
                Children = { _box, _actions }
            };
            _shell = new Border
            {
                Background = WidgetChrome.Brush("#E6181825"),
                BorderBrush = ThemeTokens.Brush(ThemeTokens.ControlStroke),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(_settings.Style.Equals("Bottom", StringComparison.OrdinalIgnoreCase) ? 16 : 10),
                Padding = new Thickness(14),
                MinWidth = 320,
                Child = inner,
                RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative)
            };
            Content = _shell;
            AttachedToVisualTree += (_, _) => AnimateOpenIfNeeded();
        }

        private Button ActionButton(ChordAction a)
        {
            Button btn = new()
            {
                Content = string.IsNullOrWhiteSpace(a.Name) ? a.Target : $"{a.Name} → {a.Target}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 8),
                Tag = a.Name
            };
            string target = a.Target;
            btn.Click += (_, _) => AppLauncher.TryLaunch(target);
            return btn;
        }

        private void HighlightMatches(string query)
        {
            string q = query.Trim();
            foreach (Control child in _actions.Children)
            {
                if (child is not Button btn)
                {
                    continue;
                }

                string name = btn.Tag as string ?? "";
                bool match = string.IsNullOrEmpty(q)
                    || name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (btn.Content?.ToString()?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
                btn.Opacity = match ? 1 : 0.45;
            }
        }

        private void AnimateOpenIfNeeded()
        {
            if (!_settings.Style.Equals("Expand", StringComparison.OrdinalIgnoreCase)
                && !_settings.Style.Equals("VectorSlide", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _shell.RenderTransform = new ScaleTransform(0.94, 0.94);
            _shell.Opacity = 0.6;
            int steps = 0;
            DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
            timer.Tick += (_, _) =>
            {
                steps++;
                double t = Math.Min(1, steps / 8.0);
                _shell.Opacity = 0.6 + (0.4 * t);
                if (_shell.RenderTransform is ScaleTransform st)
                {
                    double s = 0.94 + (0.06 * t);
                    st.ScaleX = s;
                    st.ScaleY = s;
                }
                if (t >= 1)
                {
                    timer.Stop();
                }
            };
            timer.Start();
        }
    }

    public sealed class SubstrateTileView : UserControl
    {
        public SubstrateTileView(IAudioService audio, IBrightnessService brightness, IMediaSessionService media)
        {
            SubstrateSettings settings = ModuleSettingsStore.Load("Substrate", () => new SubstrateSettings());
            TextBlock smtcTitle = new()
            {
                FontSize = 13,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextPrimary),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock smtcArtist = new()
            {
                FontSize = 11,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextTertiary),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Button playBtn = new()
            {
                Content = "⏯",
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Center
            };
            playBtn.Click += (_, _) => _ = media.PlayPauseAsync();

            void UpdateSmtc()
            {
                MediaSessionInfo? c = media.Current;
                smtcTitle.Text = c?.Title ?? "Nothing playing";
                smtcArtist.Text = c?.Artist ?? "System media";
                playBtn.Content = c?.IsPlaying == true ? "⏸" : "⏯";
            }
            UpdateSmtc();
            void onMediaChanged(object? _1, EventArgs _2)
            {
                Dispatcher.UIThread.Post(UpdateSmtc);
            }

            media.Changed += onMediaChanged;

            StackPanel smtcText = new()
            {
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { smtcTitle, smtcArtist }
            };
            Grid.SetColumn(playBtn, 0);
            Grid.SetColumn(smtcText, 1);
            Border smtc = new()
            {
                Background = ThemeTokens.Brush(ThemeTokens.SubtleFill),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new Grid
                {
                    ColumnDefinitions = [with("44,*")],
                    Children = { playBtn, smtcText }
                }
            };

            TextBlock volLabel = new()
            {
                FontSize = 12,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextSecondary),
                Margin = new Thickness(4, 0, 0, 8)
            };
            void UpdateVolLabel()
            {
                volLabel.Text = audio.IsMuted
                    ? "Volume · muted"
                    : $"Volume · {Math.Round(audio.MasterVolume * 100)}%";
            }
            UpdateVolLabel();
            void onAudioChanged(object? _1, EventArgs _2)
            {
                Dispatcher.UIThread.Post(UpdateVolLabel);
            }

            audio.Changed += onAudioChanged;

            WrapPanel tiles = new();
            if (settings.ShowMute)
            {
                tiles.Children.Add(Qs("Mute", () => audio.IsMuted = !audio.IsMuted));
            }

            tiles.Children.Add(Qs("Vol +", () => audio.MasterVolume = Math.Min(1, audio.MasterVolume + 0.05)));
            tiles.Children.Add(Qs("Vol −", () => audio.MasterVolume = Math.Max(0, audio.MasterVolume - 0.05)));
            if (brightness.IsSupported)
            {
                tiles.Children.Add(Qs("Bright +", () => brightness.Brightness = Math.Min(1, brightness.Brightness + 0.05)));
            }

            tiles.Children.Add(Qs("Media", () => Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:appsfeatures-app",
                UseShellExecute = true
            })));
            tiles.Children.Add(Qs("Settings", () => Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:",
                UseShellExecute = true
            })));

            Content = new Border
            {
                Background = WidgetChrome.Brush("#E6181825"),
                BorderBrush = ThemeTokens.Brush(ThemeTokens.ControlStroke),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                MinWidth = 340,
                Child = new StackPanel { Children = { smtc, volLabel, tiles } }
            };
            DetachedFromVisualTree += (_, _) =>
            {
                audio.Changed -= onAudioChanged;
                media.Changed -= onMediaChanged;
            };
        }

        private static Button Qs(string label, Action act)
        {
            Button b = new()
            {
                Content = label,
                Margin = new Thickness(4),
                Width = 140,
                Height = 52,
                CornerRadius = new CornerRadius(10)
            };
            b.Click += (_, _) => act();
            return b;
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
