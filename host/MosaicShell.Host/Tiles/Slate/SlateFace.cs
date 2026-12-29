using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Media.Transformation;
using Avalonia.Platform;
using Avalonia.Styling;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Slate
{
    /// <summary>
    /// What a Slate style draws over the background: its clock, its two lines of text and how they arrive. The styles
    /// are drawn after the original Slate's (credited in <c>Tiles/Slate/README.md</c>).
    /// </summary>
    public abstract class SlateFace : Panel
    {
        /// <summary>Sizes are written for a screen this high and scaled to the real one.</summary>
        private const double DesignHeight = 1080;

        private readonly List<(Control Control, TimeSpan Delay)> _arrivals = [];

        protected SlateFace(SlateSettings settings, Size screen)
        {
            Settings = settings;
            Screen = screen;
            Unit = screen.Height / DesignHeight;
            First = Text(30, FontWeight.Normal);
            Second = Text(24, FontWeight.Normal);
            Second.Opacity = 0.75;
        }

        protected SlateSettings Settings { get; }

        /// <summary>The two lines, which <see cref="Tell"/> writes.</summary>
        protected TextBlock First { get; }

        protected TextBlock Second { get; }

        protected Size Screen { get; }

        /// <summary>One design pixel.</summary>
        protected double Unit { get; }

        /// <summary>The two lines as shown now, for tests.</summary>
        public (string First, string Second) Lines => (First.Text ?? "", Second.Text ?? "");

        public static SlateFace Create(SlateSettings settings, Size screen)
        {
            SlateFace face = settings.Style switch
            {
                SlateStyles.String => new StringFace(settings, screen),
                SlateStyles.CoreUI => new CoreUIFace(settings, screen),
                SlateStyles.Picture => new PictureFace(settings, screen),
                _ => new BaseFace(settings, screen),
            };
            return face;
        }

        /// <summary>
        /// The layer behind the clock. String and CoreUI bring panels of their own, so there it is lighter; a screen
        /// without the clock gets the whole background.
        /// </summary>
        public static Control CreateBackground(SlateSettings settings, bool hasClock)
        {
            double share = settings.Style switch
            {
                SlateStyles.String when hasClock => 0.4,
                SlateStyles.CoreUI when hasClock => 0.78,
                _ => 1,
            };
            Panel layers = new();
            if (settings.Style == SlateStyles.Picture && LoadPicture(settings) is Bitmap picture)
            {
                layers.Children.Add(new Image { Source = picture, Stretch = Stretch.UniformToFill });
            }

            layers.Children.Add(new Border { Background = Fill(settings, share) });
            return layers;
        }

        public void Tell(SlateMoment moment)
        {
            First.Text = SlateText.Line(Settings.FirstLine, moment, Settings.TwentyFourHour);
            Second.Text = SlateText.Line(Settings.SecondLine, moment, Settings.TwentyFourHour);
            First.IsVisible = First.Text.Length > 0;
            Second.IsVisible = Second.Text.Length > 0;
            Show(moment);
        }

        /// <summary>Plays the arrival, or goes straight to the end with <paramref name="reducedMotion"/>.</summary>
        public void Enter(bool reducedMotion)
        {
            foreach ((Control control, TimeSpan delay) in _arrivals)
            {
                if (reducedMotion)
                {
                    control.Transitions = null;
                }
                else
                {
                    foreach (ITransition transition in control.Transitions ?? [])
                    {
                        ((TransitionBase)transition).Delay = delay;
                    }
                }

                control.RenderTransform = TransformOperations.Identity;
                control.Opacity = 1;
            }

            if (!reducedMotion)
            {
                Entered();
            }
        }

        public static Color Parse(string color)
        {
            return Color.TryParse(color, out Color parsed) ? parsed : Colors.Black;
        }

        protected virtual void Show(SlateMoment moment) { }

        /// <summary>For motion that goes on after the arrival.</summary>
        protected virtual void Entered() { }

        protected IBrush Accent => new ImmutableSolidColorBrush(Parse(Settings.AccentColor));

        protected static ImmutableSolidColorBrush Fill(SlateSettings settings, double share = 1)
        {
            return new ImmutableSolidColorBrush(Parse(settings.BackgroundColor), settings.BackgroundStrength / 100d * share);
        }

        protected TextBlock Text(double size, FontWeight weight, IBrush? colour = null)
        {
            return new TextBlock
            {
                FontSize = size * Unit,
                FontWeight = weight,
                Foreground = colour ?? new ImmutableSolidColorBrush(Parse(Settings.TextColor)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
            };
        }

        /// <summary>The two lines, one under the other.</summary>
        protected StackPanel TextLines(double firstSize = 30, double secondSize = 24)
        {
            First.FontSize = firstSize * Unit;
            Second.FontSize = secondSize * Unit;
            return new StackPanel { Spacing = 10 * Unit, Children = { First, Second } };
        }

        /// <summary>Has <paramref name="control"/> start at <paramref name="from"/> and move into place.</summary>
        protected T Arrives<T>(T control, string from, double seconds, Easing easing, double delay = 0, bool fades = false)
            where T : Control
        {
            control.RenderTransform = TransformOperations.Parse(from);
            control.Opacity = fades ? 0 : 1;
            control.Transitions =
            [
                new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromSeconds(seconds), Easing = easing },
                new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromSeconds(seconds), Easing = easing },
            ];
            _arrivals.Add((control, TimeSpan.FromSeconds(delay)));
            return control;
        }

        protected string Px(double value)
        {
            return FormattableString.Invariant($"{value:0.##}px");
        }

        /// <summary>The user's picture, or null without one or when it cannot be read.</summary>
        protected static Bitmap? LoadPicture(SlateSettings settings)
        {
            try
            {
                return settings.Picture.Length > 0 && File.Exists(settings.Picture) ? new Bitmap(settings.Picture) : null;
            }
            catch (Exception ex)
            {
                DiagnosticLog.Append("slate.log", DiagnosticLogLevel.Warning, $"picture not read: {ex.Message}");
                return null;
            }
        }
    }

    /// <summary>A huge time, stacked or on one line, in the middle or in a corner.</summary>
    internal sealed class BaseFace : SlateFace
    {
        private const double Margins = 90;
        private readonly TextBlock _hour;
        private readonly TextBlock _minute;

        public BaseFace(SlateSettings settings, Size screen)
            : base(settings, screen)
        {
            bool oneLine = settings.ClockLayout == SlateClockLayouts.OneLine;
            double size = (oneLine ? 300 : 330) * settings.ClockSize / 100.0;
            (FontWeight hour, FontWeight minute) = settings.ClockWeight switch
            {
                SlateClockWeights.Light => (FontWeight.Light, FontWeight.Light),
                SlateClockWeights.Bold => (FontWeight.Bold, FontWeight.Bold),
                _ => (FontWeight.Bold, FontWeight.Light),
            };
            _hour = Text(size, hour, Accent);
            _minute = Text(size, minute);
            HorizontalAlignment across = settings.ClockPlace switch
            {
                SlateClockPlaces.TopLeft or SlateClockPlaces.BottomLeft => HorizontalAlignment.Left,
                SlateClockPlaces.TopRight or SlateClockPlaces.BottomRight => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Center,
            };
            VerticalAlignment down = settings.ClockPlace switch
            {
                SlateClockPlaces.TopLeft or SlateClockPlaces.TopRight => VerticalAlignment.Top,
                SlateClockPlaces.BottomLeft or SlateClockPlaces.BottomRight => VerticalAlignment.Bottom,
                _ => VerticalAlignment.Center,
            };

            // The font leaves empty space above and below its digits. A smaller line height would cut them off.
            double empty = size * Unit * 0.21;
            StackPanel clock = new()
            {
                Orientation = oneLine ? Orientation.Horizontal : Orientation.Vertical,
                HorizontalAlignment = across,
                Margin = new Thickness(0, -empty, 0, -empty),
                Children = { _hour, _minute },
            };
            _minute.Margin = oneLine ? default : new Thickness(0, -size * Unit * 0.515, 0, 0);
            StackPanel lines = TextLines();
            lines.Margin = new Thickness(0, 40 * Unit, 0, 0);
            foreach (Control part in lines.Children.Concat([_hour, _minute]))
            {
                part.HorizontalAlignment = across;
            }

            Children.Add(Arrives(
                new StackPanel
                {
                    HorizontalAlignment = across,
                    VerticalAlignment = down,
                    Margin = new Thickness(Margins * Unit),
                    Children = { clock, lines },
                },
                $"translate(0px, {Px(60 * Unit)})", 1, new SineEaseOut(), fades: true));
        }

        protected override void Show(SlateMoment moment)
        {
            (_hour.Text, string minute) = SlateText.HourAndMinute(moment.Now, Settings.TwentyFourHour);
            _minute.Text = Settings.ClockLayout == SlateClockLayouts.OneLine ? ":" + minute : minute;
        }
    }

    /// <summary>The time in words over four strips that drop in one after another, with a line that draws itself.</summary>
    internal sealed class StringFace : SlateFace
    {
        private const int Strips = 4;
        private readonly TextBlock _hour;
        private readonly TextBlock _minute;

        public StringFace(SlateSettings settings, Size screen)
            : base(settings, screen)
        {
            Canvas strips = new();
            for (int i = 0; i < Strips; i++)
            {
                // Whole pixels, so no gap shows between two strips.
                double left = Math.Round(Screen.Width * i / Strips);
                Border strip = new()
                {
                    Width = Math.Round(Screen.Width * (i + 1) / Strips) - left,
                    Height = Screen.Height,
                    Background = Fill(settings),
                };
                Canvas.SetLeft(strip, left);
                strips.Children.Add(Arrives(strip, $"translate(0px, {Px(-Screen.Height)})", 1, new SineEaseInOut(), delay: i * 0.1));
            }

            Children.Add(strips);
            _hour = Text(120, FontWeight.Bold);
            _minute = Text(120, FontWeight.Thin);
            Border line = new() { Height = Math.Max(1, 3 * Unit), Width = 760 * Unit, Background = Accent };
            StackPanel lines = TextLines();
            StackPanel words = new()
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 28 * Unit,
                Children =
                {
                    Arrives(
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Spacing = 36 * Unit,
                            Children = { _hour, _minute },
                        },
                        $"translate(0px, {Px(40 * Unit)})", 0.8, new SineEaseOut(), delay: 1.2, fades: true),
                    Arrives(line, "scaleX(0)", 1, new SineEaseInOut(), delay: 1),
                    Arrives(lines, $"translate(0px, {Px(-20 * Unit)})", 0.8, new SineEaseOut(), delay: 1.4, fades: true),
                },
            };
            if (LoadPicture(settings) is Bitmap picture)
            {
                words.Children.Insert(0, Arrives(
                    new Border
                    {
                        Width = 260 * Unit,
                        Height = 260 * Unit,
                        CornerRadius = new CornerRadius(130 * Unit),
                        ClipToBounds = true,
                        Child = new Image { Source = picture, Stretch = Stretch.UniformToFill },
                    },
                    "scale(0.9)", 0.8, new SineEaseOut(), delay: 1.2, fades: true));
            }

            Children.Add(words);
        }

        protected override void Show(SlateMoment moment)
        {
            (_hour.Text, _minute.Text) = SlateText.InWords(TimeOnly.FromDateTime(moment.Now));
        }
    }

    /// <summary>
    /// Three tiles, as in Tessera's style of this name: a turning logo or the user's picture, and one for each line. The
    /// tile with the time is the large one, and fills up over the hour.
    /// </summary>
    internal sealed class CoreUIFace : SlateFace
    {
        private const double Side = 584;
        private const double Gap = 24;
        private const double LineWidth = 800;
        private const double ShortHeight = 224;
        private static readonly TimeSpan OneTurn = TimeSpan.FromSeconds(24);
        private readonly Image? _logo;
        private readonly LineTile _firstTile;
        private readonly LineTile _secondTile;

        public CoreUIFace(SlateSettings settings, Size screen)
            : base(settings, screen)
        {
            Control inside;
            if (LoadPicture(settings) is Bitmap picture)
            {
                inside = new Image { Source = picture, Stretch = Stretch.UniformToFill };
            }
            else
            {
                inside = _logo = new Image
                {
                    Source = new Bitmap(AssetLoader.Open(new Uri("avares://MosaicShell.Host/Assets/MosaicShell.png"))),
                    Width = 352 * Unit,
                    Height = 352 * Unit,
                    Stretch = Stretch.Uniform,
                    RenderTransform = new RotateTransform(),
                };
            }

            Border first = Tile(inside);
            (first.Width, first.Height) = (Side * Unit, Side * Unit);
            _firstTile = Line(First);
            _secondTile = Line(Second);
            StackPanel lines = new() { Spacing = Gap * Unit, Children = { _firstTile.Tile, _secondTile.Tile } };
            Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = Gap * Unit,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    Arrives(first, $"translate({Px(-60 * Unit)}, 0px)", 0.8, new SineEaseOut(), delay: 0.2, fades: true),
                    lines,
                },
            });
            _ = Arrives(_firstTile.Tile, $"translate({Px(60 * Unit)}, 0px)", 0.8, new SineEaseOut(), delay: 0.35, fades: true);
            _ = Arrives(_secondTile.Tile, $"translate({Px(60 * Unit)}, 0px)", 0.8, new SineEaseOut(), delay: 0.5, fades: true);
        }

        /// <summary>How far the time's tile is filled, from 0 to 1; null without the time.</summary>
        public double? HourPassed { get; private set; }

        protected override void Show(SlateMoment moment)
        {
            bool firstIsTime = Settings.FirstLine == SlateLines.Time;
            bool secondIsTime = !firstIsTime && Settings.SecondLine == SlateLines.Time;
            HourPassed = firstIsTime || secondIsTime ? moment.Now.TimeOfDay.TotalHours % 1 : null;
            Arrange(_firstTile, First, firstIsTime, Second);
            Arrange(_secondTile, Second, secondIsTime, First);
        }

        protected override void Entered()
        {
            if (_logo is null)
            {
                return;
            }

            Animation turning = new()
            {
                Duration = OneTurn,
                IterationCount = IterationCount.Infinite,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(RotateTransform.AngleProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(RotateTransform.AngleProperty, 360d) } },
                },
            };
            _ = turning.RunAsync(_logo);
        }

        private void Arrange(LineTile line, TextBlock text, bool isTime, TextBlock other)
        {
            const double rest = Side - Gap;
            bool otherIsTime = HourPassed is not null && !isTime;
            double height = !other.IsVisible ? Side : isTime ? rest - ShortHeight : otherIsTime ? ShortHeight : rest / 2;
            line.Tile.IsVisible = text.IsVisible;
            line.Tile.Height = height * Unit;
            line.Fill.Width = isTime ? LineWidth * Unit * HourPassed!.Value : 0;
            text.FontSize = (isTime ? 168 : 76) * Unit;
        }

        private LineTile Line(TextBlock text)
        {
            text.Opacity = 1;
            text.FontWeight = FontWeight.SemiBold;
            Border fill = new()
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new ImmutableSolidColorBrush(Parse(Settings.AccentColor), 0.42),
            };
            Border tile = Tile(new Panel
            {
                Children =
                {
                    fill,
                    // A long date gets smaller rather than cut.
                    new Viewbox
                    {
                        StretchDirection = StretchDirection.DownOnly,
                        Margin = new Thickness(56 * Unit, 0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = text,
                    },
                },
            });
            tile.Width = LineWidth * Unit;
            return new LineTile(tile, fill);
        }

        /// <summary>A step from the background towards the text, so it stands out on a light one too.</summary>
        private Border Tile(Control inside)
        {
            Color back = Parse(Settings.BackgroundColor);
            Color text = Parse(Settings.TextColor);
            Color raised = Color.FromRgb(Step(back.R, text.R), Step(back.G, text.G), Step(back.B, text.B));
            return new Border
            {
                CornerRadius = new CornerRadius(40 * Unit),
                ClipToBounds = true,
                Background = new ImmutableSolidColorBrush(raised, Settings.BackgroundStrength / 100d * 0.94),
                BorderBrush = new ImmutableSolidColorBrush(text, 0.07),
                BorderThickness = new Thickness(Math.Max(1, 2 * Unit)),
                Child = inside,
            };
        }

        private static byte Step(byte from, byte to)
        {
            return (byte)(from + ((to - from) * 0.06));
        }

        private readonly record struct LineTile(Border Tile, Border Fill);
    }

    /// <summary>The user's picture, which fills the background, under two lines with a shadow.</summary>
    internal sealed class PictureFace : SlateFace
    {
        public PictureFace(SlateSettings settings, Size screen)
            : base(settings, screen)
        {
            StackPanel lines = TextLines(150, 40);
            lines.VerticalAlignment = VerticalAlignment.Center;
            lines.Effect = new DropShadowEffect { BlurRadius = 24 * Unit, OffsetX = 0, OffsetY = 4 * Unit, Color = Colors.Black, Opacity = 0.8 };
            Children.Add(Arrives(lines, $"translate(0px, {Px(40 * Unit)})", 1, new SineEaseOut(), fades: true));
        }
    }
}
