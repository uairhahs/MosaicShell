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
        Color accent,
        DateTime now,
        TimeZoneInfo zone,
        bool smooth,
        FontFamily font)
    {
        private readonly Color _text = Color.Parse(settings.TextColor);
        private readonly Color _accent = accent;
        private readonly Color _fill = Color.Parse(settings.FillColor);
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
                "Smart" => Smart,
                "Text" => Words,
                "Light" => Light,
                "Graph" => Graph,
                "Measure" => Measure,
                _ => Square,
            };
            style();
        }

        private void Square()
        {
            Centered(_digits.Hour, 267, FontWeight.Bold, Text, _width / 2, 110);
            Centered(_digits.Minute, 267, FontWeight.Bold, Text, _width / 2, 320);
        }

        /// <summary>The time inside an open ring that fills over the hour, with the date in its gap.</summary>
        private void Arc()
        {
            if (settings.RingAround == ChronoRings.Date)
            {
                ArcOverDate();
                return;
            }

            const double Radius = 192;
            const double Start = 135;
            const double Sweep = 270;
            Point centre = new(_width / 2, 206);
            HourRing(centre, Radius, Start, Sweep);
            Centered($"{_digits.Hour}:{_digits.Minute}", 112, FontWeight.SemiBold, Text, centre.X, centre.Y);
            if (settings.ShowDate)
            {
                Centered(now.ToString("ddd d MMM", CultureInfo.CurrentCulture), 34, FontWeight.Medium, new ImmutableSolidColorBrush(_text, 0.85), centre.X, 344);
            }
        }

        /// <summary>The hour above the minutes, close over a short arc with the date under it.</summary>
        private void ArcOverDate()
        {
            Point centre = new(_width / 2, 626);
            Centered(_digits.Hour, 267, FontWeight.Normal, Text, centre.X, 105);
            Centered(_digits.Minute, 267, FontWeight.Normal, Text, centre.X, 305);
            HourRing(centre, 202, 208, 124);
            if (settings.ShowDate)
            {
                Centered(now.ToString("ddd d MMM", CultureInfo.CurrentCulture), 40, FontWeight.Medium, new ImmutableSolidColorBrush(_text, 0.85), centre.X, 494);
            }
        }

        /// <summary>An arc that fills up over the hour.</summary>
        private void HourRing(Point centre, double radius, double start, double sweep)
        {
            const double Thickness = 12;
            context.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(_text, 0.2), Thickness, lineCap: PenLineCap.Round), ArcOf(centre, radius, start, sweep));
            context.DrawGeometry(
                null,
                new ImmutablePen(new ImmutableSolidColorBrush(_accent), Thickness, lineCap: PenLineCap.Round),
                ArcOf(centre, radius, start, Math.Max(0.1, sweep * ChronoLayout.HourPassed(now))));
        }

        /// <summary>The time and the date as one block: the date is as wide as the time.</summary>
        private void Smart()
        {
            const double DigitHeight = 95;
            const double LetterHeight = 24;
            const double Space = 26;
            const double BetweenSeconds = 10;
            TextLayout time = Layout($"{_digits.Hour}:{_digits.Minute}", 133, FontWeight.SemiBold, Text);
            TextLayout seconds = Layout(settings.ShowSeconds ? now.ToString("ss", CultureInfo.InvariantCulture) : "", 48, FontWeight.Normal, new ImmutableSolidColorBrush(_text, 0.65));
            double wide = time.Width + (settings.ShowSeconds ? BetweenSeconds + seconds.Width : 0);
            double left = (_width - wide) / 2;
            double top = (_height - DigitHeight - (settings.ShowDate ? Space + LetterHeight : 0)) / 2;
            double timeLine = top + DigitHeight + (settings.ShowDate && settings.DateAbove ? LetterHeight + Space : 0);
            time.Draw(context, new Point(left, timeLine - time.Baseline));
            seconds.Draw(context, new Point(left + wide - seconds.Width, timeLine - seconds.Baseline));
            if (settings.ShowDate)
            {
                const double Largest = 36;
                string text = now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
                IBrush quiet = new ImmutableSolidColorBrush(_text, 0.85);
                double size = Math.Min(Largest, Largest * wide / Layout(text, Largest, FontWeight.Medium, quiet).Width);
                TextLayout date = Layout(text, size, FontWeight.Medium, quiet);
                double dateLine = settings.DateAbove ? top + LetterHeight : timeLine + Space + LetterHeight;
                date.Draw(context, new Point((_width - date.Width) / 2, dateLine - date.Baseline));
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

        /// <summary>A clock face: twelve marks, two hands and a thin one for the seconds.</summary>
        private void Graph()
        {
            const double Edge = 194;
            Point centre = new(_width / 2, _width / 2);
            ChronoHands hands = ChronoLayout.Hands(now, smooth);
            for (int hour = 0; hour < 12; hour++)
            {
                bool quarter = hour % 3 == 0;
                context.DrawLine(
                    new ImmutablePen(new ImmutableSolidColorBrush(_text, quarter ? 1 : 0.55), quarter ? 9 : 5, lineCap: PenLineCap.Round),
                    On(centre, Edge - (quarter ? 26 : 14), hour * 30),
                    On(centre, Edge, hour * 30));
            }

            string digits = $"{_digits.Hour}:{_digits.Minute}";
            if (settings.Digits == ChronoDigits.Inside)
            {
                // In the half the hour hand is not in, and under the hands.
                double side = Math.Cos(hands.Hour * Math.PI / 180) >= 0 ? 1 : -1;
                Centered(digits, 50, FontWeight.SemiBold, new ImmutableSolidColorBrush(_text, 0.8), centre.X, centre.Y + (side * 88));
            }
            else if (settings.Digits == ChronoDigits.Below)
            {
                Centered(digits, 76, FontWeight.SemiBold, Text, centre.X, _height - 38);
            }

            Hand(centre, hands.Hour, 0, 98, 17, _text);
            Hand(centre, hands.Minute, 0, 150, 11, _text);
            if (settings.ShowSeconds)
            {
                Hand(centre, hands.Second, -34, 164, 4, _accent);
            }

            context.DrawEllipse(new ImmutableSolidColorBrush(settings.ShowSeconds ? _accent : _text), null, centre, 11, 11);
        }

        private void Hand(Point centre, double degrees, double from, double to, double thickness, Color color)
        {
            context.DrawLine(
                new ImmutablePen(new ImmutableSolidColorBrush(color), thickness, lineCap: PenLineCap.Round),
                On(centre, from, degrees - 90),
                On(centre, to, degrees - 90));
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
                    context.FillRectangle(new ImmutableSolidColorBrush(_fill), box);
                    UpwardDigits(Text);
                    using (context.PushGeometryClip(Water(Width, Height)))
                    {
                        context.FillRectangle(new ImmutableSolidColorBrush(_accent), box);
                        UpwardDigits(new ImmutableSolidColorBrush(_fill));
                    }
                }

                context.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(_accent), 3), pill);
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

        private TextLayout Layout(string text, double size, FontWeight weight, IBrush brush, double spacing = 0)
        {
            return new TextLayout(text, new Typeface(font, FontStyle.Normal, weight), size, brush, letterSpacing: spacing);
        }

        /// <summary>One line around a point, made smaller if it is wider than the clock.</summary>
        private void Centered(string text, double size, FontWeight weight, IBrush brush, double x, double y)
        {
            TextLayout line = Layout(text, size, weight, brush);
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
            draw.ArcTo(On(centre, radius, start + sweep), new Size(radius, radius), 0, isLargeArc: sweep > 180, SweepDirection.Clockwise);
            draw.EndFigure(isClosed: false);
            return arc;
        }
    }
}
