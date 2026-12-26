using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using MosaicShell.Core.Modules.Chrono;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>One picture of Chrono's clock, in the units of <see cref="ChronoLayout.Units"/>.</summary>
    /// <remarks>
    /// The styles follow ModularClocks (https://github.com/Jax-Core/ModularClocks), Copyright (c) 2022 JaxCore, used
    /// under the MIT License. The full notice is in <c>Tiles/Chrono/README.md</c>.
    /// </remarks>
    internal sealed class ChronoDrawing(
        DrawingContext context,
        ChronoSettings settings,
        DateTime now,
        TimeZoneInfo zone,
        bool smooth,
        FontFamily font)
    {
        private readonly Color _text = Color.Parse(settings.TextColor);
        private readonly Color _accent = Color.Parse(settings.AccentColor);
        private readonly double _width = ChronoLayout.Units(settings).Width;
        private readonly double _height = ChronoLayout.Units(settings).Height;
        private readonly (string Hour, string Minute) _digits = ChronoText.Digits(now, settings.TwentyFourHour);
        private readonly double _minutePassed = ChronoLayout.MinutePassed(now, smooth);

        private IBrush Text => new ImmutableSolidColorBrush(_text);

        public void Draw()
        {
            Action style = settings.Style switch
            {
                "Arc" => Arc,
                "16" => Sixteen,
                "Smart" => Smart,
                "Text" => Words,
                "Light" => Light,
                "Graph" => Graph,
                "Measure" => Measure,
                "Tech" => Tech,
                "CircTech" => CircTech,
                _ => Square,
            };
            style();
        }

        private void Square()
        {
            Centered(_digits.Hour, 267, FontWeight.Bold, Text, _width / 2, 110);
            Centered(_digits.Minute, 267, FontWeight.Bold, Text, _width / 2, 320);
        }

        private void Arc()
        {
            const double Radius = 202;
            const double Cut = Radius + 16;
            Point centre = new(_width / 2, 540);
            Rect minutes = new(0, 190, _width, 220);
            Centered(_digits.Hour, 267, FontWeight.Normal, Text, _width / 2, 105);
            using (context.PushGeometryClip(new CombinedGeometry(
                GeometryCombineMode.Exclude,
                new RectangleGeometry(minutes),
                new EllipseGeometry(new Rect(centre.X - Cut, centre.Y - Cut, Cut * 2, Cut * 2)))))
            using (context.PushOpacityMask(Fade(Colors.White, new RelativePoint(0, 0.1, RelativeUnit.Relative), new RelativePoint(0, 0.85, RelativeUnit.Relative)), minutes))
            {
                Centered(_digits.Minute, 267, FontWeight.Normal, Text, _width / 2, 300);
            }

            IBrush line = Fade(_accent, new RelativePoint(1, 0, RelativeUnit.Relative), new RelativePoint(0, 0, RelativeUnit.Relative));
            context.DrawGeometry(null, new Pen(line, 10, lineCap: PenLineCap.Round), ArcOf(centre, Radius, -152, 124));
            if (settings.ShowDate)
            {
                Centered(now.ToString("d ddd MMM", CultureInfo.CurrentCulture), 30, FontWeight.Medium, new ImmutableSolidColorBrush(_accent), _width / 2, 400);
            }
        }

        private void Sixteen()
        {
            double middle = _height / 2;
            if (settings.ShowDate)
            {
                Centered(now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture), 37, FontWeight.Medium, new ImmutableSolidColorBrush(_text, 0.8), _width / 2, 24);
                middle = 118;
            }

            string time = $"{_digits.Hour}:{_digits.Minute}" + (settings.ShowSeconds ? now.ToString(":ss", CultureInfo.InvariantCulture) : "");
            Centered(time, 133, FontWeight.ExtraBold, Text, _width / 2, middle);
        }

        private void Smart()
        {
            double middle = settings.ShowDate ? 50 : _height / 2;
            TextLayout time = Layout($"{_digits.Hour}:{_digits.Minute}", 93, FontWeight.SemiBold, Text);
            TextLayout seconds = Layout(settings.ShowSeconds ? now.ToString("ss", CultureInfo.InvariantCulture) : "", 36, FontWeight.Medium, new ImmutableSolidColorBrush(_text, 0.7));
            double left = (_width - time.Width - seconds.Width - 8) / 2;
            time.Draw(context, new Point(left, middle - (time.Height / 2)));
            // On the time's baseline.
            seconds.Draw(context, new Point(left + time.Width + 8, middle - (time.Height / 2) + time.Baseline - seconds.Baseline));
            if (settings.ShowDate)
            {
                Centered(now.ToString("ddd, d MMM", CultureInfo.CurrentCulture), 27, FontWeight.Medium, Text, _width / 2, 125);
            }
        }

        private void Words()
        {
            (string hour, string minute) = ChronoText.Words(now);
            TextLayout quiet = Layout(hour, 67, FontWeight.Normal, new ImmutableSolidColorBrush(_accent, 0.6));
            TextLayout loud = Layout(minute, 67, FontWeight.SemiBold, Text);
            double wide = quiet.Width + 18 + loud.Width;
            double fit = Math.Min(1, _width / wide);
            using (context.PushTransform(Matrix.CreateScale(fit, fit) * Matrix.CreateTranslation(_width / 2, _height / 2)))
            {
                quiet.Draw(context, new Point(-wide / 2, -quiet.Height / 2));
                loud.Draw(context, new Point((wide / 2) - loud.Width, -loud.Height / 2));
            }
        }

        private void Light()
        {
            (string hour, string minute) = ChronoText.Words(now);
            Left(now.ToString("dddd", CultureInfo.CurrentCulture), 80, FontWeight.Light, Text, 8, 48, 2);
            context.DrawLine(new ImmutablePen(Text.ToImmutable(), 3), new Point(0, 104), new Point(484, 104));
            context.DrawEllipse(Text, null, new Point(494, 104), 5, 5);
            Left($"{hour} {minute}".ToUpperInvariant(), 21, FontWeight.Medium, Text, 14, 134, 7);
            string zoneName = zone.IsDaylightSavingTime(now) ? zone.DaylightName : zone.StandardName;
            Left(zoneName, 17, FontWeight.Normal, Text, 14, 163, 2);
            if (settings.ShowDate)
            {
                Left(now.ToString("yyyy | MM | dd", CultureInfo.InvariantCulture), 17, FontWeight.Normal, Text, 14, 189, 2);
            }
        }

        private void Graph()
        {
            Point centre = new(_width / 2, _height / 2);
            ChronoHands hands = ChronoLayout.Hands(now, smooth);
            using (context.PushOpacity(0.3))
            {
                Hand(centre, hands.Hour, 75, 24);
                Hand(centre, hands.Minute, 125, 16);
                if (settings.ShowSeconds)
                {
                    Hand(centre, hands.Second, 150, 12);
                }
            }

            string[] numbers = settings.ShowSeconds
                ? [_digits.Hour, _digits.Minute, now.ToString("ss", CultureInfo.InvariantCulture)]
                : [_digits.Hour, _digits.Minute];
            for (int i = 0; i < numbers.Length; i++)
            {
                Centered(numbers[i], 93, FontWeight.SemiBold, Text, centre.X + ((i - ((numbers.Length - 1) / 2.0)) * 160), centre.Y);
            }
        }

        private void Hand(Point centre, double degrees, double length, double thickness)
        {
            context.DrawLine(
                new ImmutablePen(new ImmutableSolidColorBrush(_accent), thickness, lineCap: PenLineCap.Round),
                centre,
                On(centre, length, degrees - 90));
        }

        /// <summary>Drawn standing, and turned with everything in it to lie.</summary>
        private void Measure()
        {
            const double Width = 100;
            const double Height = 400;
            Matrix turn = settings.Upright ? Matrix.Identity : Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(Height, 0);
            Rect box = new(2, 2, Width - 4, Height - 4);
            RectangleGeometry pill = new(box, (Width / 2) - 2, (Width / 2) - 2);
            using (context.PushTransform(turn))
            {
                using (context.PushGeometryClip(pill))
                {
                    context.FillRectangle(new ImmutableSolidColorBrush(_accent), box);
                    UpwardDigits(Text);
                    using (context.PushGeometryClip(Water(Width, Height)))
                    {
                        context.FillRectangle(Text, box);
                        UpwardDigits(new ImmutableSolidColorBrush(_accent));
                    }
                }

                context.DrawGeometry(null, new ImmutablePen(Text.ToImmutable(), 3), pill);
            }

            void UpwardDigits(IBrush brush)
            {
                using (context.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(Width / 2, Height / 2)))
                {
                    Centered(_digits.Hour + _digits.Minute, 104, FontWeight.Normal, brush, 0, 0);
                }
            }
        }

        /// <summary>What has filled so far, with a wave on top that rolls twice in five seconds.</summary>
        private StreamGeometry Water(double width, double height)
        {
            const double Swell = 6;
            double level = height * (1 - _minutePassed);
            double phase = _minutePassed * 24 * 2 * Math.PI;
            StreamGeometry water = new();
            using StreamGeometryContext draw = water.Open();
            draw.BeginFigure(new Point(0, height), isFilled: true);
            for (double x = 0; x <= width; x += 5)
            {
                draw.LineTo(new Point(x, level + (Swell * Math.Sin((x / width * 2 * Math.PI) + phase))));
            }

            draw.LineTo(new Point(width, height));
            draw.EndFigure(isClosed: true);
            return water;
        }

        private void Tech()
        {
            // The frame's own coordinates, from the source's drawing.
            using (context.PushTransform(Matrix.CreateTranslation(-80, -126)))
            {
                Point middle = new(250, 250);
                context.DrawGeometry(
                    new RadialGradientBrush
                    {
                        GradientStops = { new GradientStop(Color.FromArgb(0, 0xff, 0, 0x1a), 0), new GradientStop(Color.FromArgb(44, 0xff, 0, 0x1a), 1) },
                    },
                    null,
                    new PolylineGeometry([new(407.4, 177.5), new(383.5, 136.1), new(116.5, 136.1), new(92.6, 177.5), new(226.1, 408.7), new(273.9, 408.7)], isFilled: true));

                PolylineGeometry corner = new(
                    [new(273.9, 408.7), new(226.1, 408.7), new(177.5, 324.5), new(179.1, 324.5), new(216.9, 389.8), new(283.1, 389.8), new(320.9, 324.5), new(322.6, 324.5)],
                    isFilled: true);
                for (int turn = 0; turn < 3; turn++)
                {
                    using (context.PushTransform(Turned(turn * 120, new Point(250, 240.75))))
                    {
                        context.DrawGeometry(new ImmutableSolidColorBrush(_accent), null, corner);
                    }
                }

                PolylineGeometry trace = new([new(187, 90.8), new(192.7, 100.6), new(249.2, 100.6), new(252.2, 105.9), new(313.1, 105.9)], isFilled: false);
                ImmutablePen dashes = new(Text.ToImmutable(), 2, new ImmutableDashStyle([8, 2, 1, 2], 0));
                Matrix side = Turned(120, new Point(244.5, 233.5));
                foreach (Matrix place in (Matrix[])[side, side * Matrix.CreateScale(-1, 1) * Matrix.CreateTranslation(499.4, 0)])
                {
                    using (context.PushTransform(place))
                    {
                        context.DrawGeometry(null, dashes, trace);
                    }
                }

                ImmutableDashStyle ticks = new([0.25, 0.92], 0);
                context.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(_text, 0.25), 6, ticks), ArcOf(middle, 89, -90, 360));
                context.DrawGeometry(null, new ImmutablePen(Text.ToImmutable(), 6, ticks), ArcOf(middle, 89, -90, _minutePassed * 360));
                Centered(_digits.Hour + _digits.Minute, 42, FontWeight.Bold, Text, middle.X, middle.Y);
            }

            if (settings.ShowDate)
            {
                Left(now.ToString("dddd", CultureInfo.CurrentCulture), 36, FontWeight.SemiBold, Text, 352, 60);
                Left(now.ToString("d MMMM yyyy", CultureInfo.CurrentCulture), 24, FontWeight.Medium, Text, 352, 98);
                Left($"Day {now.DayOfYear}, week {ISOWeek.GetWeekOfYear(now)}", 20, FontWeight.Normal, new ImmutableSolidColorBrush(_text, 0.7), 352, 130);
            }
        }

        private void CircTech()
        {
            Point centre = new(_width / 2, _height / 2);
            // Whole turns of what looks the same, so nothing jumps when the minute starts over.
            double slow = _minutePassed * 180;
            double fast = _minutePassed * -2160;
            LinearGradientBrush sea = new()
            {
                StartPoint = new RelativePoint(0, 5, RelativeUnit.Absolute),
                EndPoint = new RelativePoint(0, _height - 5, RelativeUnit.Absolute),
                GradientStops = { new GradientStop(Color.FromRgb(0x41, 0xbb, 0xa6), 0), new GradientStop(Color.FromRgb(0x0b, 0x71, 0x9d), 1) },
            };
            Pen outer = new(sea, 4, lineCap: PenLineCap.Round);
            context.DrawGeometry(null, outer, ArcOf(centre, 230, slow, 140));
            context.DrawGeometry(null, outer, ArcOf(centre, 230, slow + 180, 140));

            ImmutablePen dots = new(Brushes.White.ToImmutable(), 3, new ImmutableDashStyle([0.01, 34], 0), PenLineCap.Round);
            context.DrawGeometry(null, dots, ArcOf(centre, 195, 0, 360));
            ImmutablePen ticks = new(new ImmutableSolidColorBrush(Color.FromRgb(140, 140, 140)), 12, new ImmutableDashStyle([0.1, 0.5], 0));
            context.DrawGeometry(null, ticks, ArcOf(centre, 180, 90, _minutePassed * 360));

            ImmutableSolidColorBrush ring = new(_accent);
            for (int quarter = 0; quarter < 4; quarter++)
            {
                double start = fast + (quarter * 90);
                context.DrawGeometry(null, new ImmutablePen(ring, 1), ArcOf(centre, 140, start, 75));
                context.DrawGeometry(null, new ImmutablePen(ring, 8), ArcOf(centre, 130, start, 75));
            }

            Centered(_digits.Hour + _digits.Minute, 62, FontWeight.Bold, Text, centre.X, centre.Y, 2);
        }

        private TextLayout Layout(string text, double size, FontWeight weight, IBrush brush, double spacing = 0)
        {
            return new TextLayout(text, new Typeface(font, FontStyle.Normal, weight), size, brush, letterSpacing: spacing);
        }

        /// <summary>One line around a point, made smaller if it is wider than the clock.</summary>
        private void Centered(string text, double size, FontWeight weight, IBrush brush, double x, double y, double spacing = 0)
        {
            TextLayout line = Layout(text, size, weight, brush, spacing);
            double fit = Math.Min(1, Math.Max(_width, _height) / line.Width);
            using (context.PushTransform(Matrix.CreateScale(fit, fit) * Matrix.CreateTranslation(x, y)))
            {
                line.Draw(context, new Point(-line.Width / 2, -line.Height / 2));
            }
        }

        /// <summary>One line from <paramref name="x"/>, made smaller if it runs out of the clock.</summary>
        private void Left(string text, double size, FontWeight weight, IBrush brush, double x, double middle, double spacing = 0)
        {
            TextLayout line = Layout(text, size, weight, brush, spacing);
            double fit = Math.Min(1, (_width - x) / line.Width);
            using (context.PushTransform(Matrix.CreateScale(fit, fit) * Matrix.CreateTranslation(x, middle)))
            {
                line.Draw(context, new Point(0, -line.Height / 2));
            }
        }

        private static LinearGradientBrush Fade(Color color, RelativePoint from, RelativePoint to)
        {
            return new LinearGradientBrush
            {
                StartPoint = from,
                EndPoint = to,
                GradientStops = { new GradientStop(color, 0), new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1) },
            };
        }

        private static Matrix Turned(double degrees, Point around)
        {
            return Matrix.CreateTranslation(-around.X, -around.Y)
                * Matrix.CreateRotation(degrees * Math.PI / 180)
                * Matrix.CreateTranslation(around.X, around.Y);
        }

        private static Point On(Point centre, double radius, double degrees)
        {
            double angle = degrees * Math.PI / 180;
            return new Point(centre.X + (radius * Math.Cos(angle)), centre.Y + (radius * Math.Sin(angle)));
        }

        /// <summary>Part of a circle, clockwise from <paramref name="start"/> (0 is to the right).</summary>
        private static StreamGeometry ArcOf(Point centre, double radius, double start, double sweep)
        {
            StreamGeometry arc = new();
            using StreamGeometryContext draw = arc.Open();
            draw.BeginFigure(On(centre, radius, start), isFilled: false);
            // In two halves: a single arc cannot come back to where it began.
            foreach (double end in (double[])[start + (sweep / 2), start + sweep])
            {
                draw.ArcTo(On(centre, radius, end), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.Clockwise);
            }

            draw.EndFigure(isClosed: false);
            return arc;
        }
    }
}
