using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// The audio visualizer. It reads the sound of the default output about thirty times a second and draws what
    /// <see cref="PulseGeometry"/> lays out. Saved settings show at once.
    /// </summary>
    public sealed class PulseTileView(IAudioLevelService sound, IMediaSessionService media, ISystemAccent systemAccent)
        : FramelessTileView<PulseSettings>(ModuleIds.Pulse)
    {
        private const double TickMs = 33;

        /// <summary>How solid a fading bar is in silence, so the widget can still be found.</summary>
        private const double FaintestBar = 0.1;

        private const double ReflectionOpacity = 0.35;

        /// <summary>How long the widget takes to come back with the sound, and to go once it has died away.</summary>
        private const double AppearMs = 150;
        private const double DisappearMs = 600;

        private readonly AudioSpectrum _spectrum = new();
        private readonly float[] _samples = new float[AudioSpectrum.Size];
        private PulseLevels[] _levels = [];
        private PulseMosaic? _mosaic;
        private (byte A, byte R, byte G, byte B) _accent = systemAccent.Current;
        private long _tickedAt;

        protected override Size NaturalSize
        {
            get
            {
                (double width, double height) = PulseGeometry.Size(Settings);
                return new Size(width, height);
            }
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _tickedAt = Environment.TickCount64;
            sound.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            sound.Stop();
        }

        protected override void OnSettingsLoaded()
        {
            _levels = Settings.VisualizerType == PulseShapes.Wave
                ? [.. PulseGeometry.WaveLayers.Select(l => new PulseLevels(Settings.Bands * l.BandFactor))]
                : [new PulseLevels(Settings.Bands)];
            _mosaic = Settings.VisualizerType != PulseShapes.Mosaic ? null
                : _mosaic?.Fits(Settings) == true ? _mosaic
                : new PulseMosaic(Settings);
        }

        protected override int ScaleToFit(Size room)
        {
            return PulseGeometry.ScaleToFit(Settings, room.Width, room.Height);
        }

        protected override TimeSpan NextTick()
        {
            return TimeSpan.FromMilliseconds(TickMs);
        }

        protected override void Tick()
        {
            long now = Environment.TickCount64;
            double elapsed = now - _tickedAt;
            _tickedAt = now;
            bool wasMoving = IsMoving();
            sound.CopyLatest(_samples);
            _spectrum.Analyze(_samples);
            foreach (PulseLevels levels in _levels)
            {
                levels.Update(_spectrum, sound.SampleRate, Settings, elapsed);
            }

            _mosaic?.Step(_levels[0].Values, elapsed);

            bool hidden = (Settings.OnlyWhilePlaying && media.Current?.IsPlaying != true) || (Settings.HideInSilence && !IsMoving());
            SetPresence(Math.Clamp(Presence + (hidden ? -elapsed / DisappearMs : elapsed / AppearMs), 0, 1));

            // Silence looks the same every time; draw it once, and again when the system accent changes.
            (byte A, byte R, byte G, byte B) accent = systemAccent.Current;
            if (accent != _accent || (Presence > 0 && (wasMoving || IsMoving())))
            {
                _accent = accent;
                InvalidateVisual();
            }
        }

        private bool IsMoving()
        {
            return _levels.Any(l => l.Values.Any(v => v > 0)) || _mosaic?.IsMoving == true;
        }

        protected override void Draw(DrawingContext context, double scale)
        {
            (double width, double height) = PulseGeometry.Size(Settings);
            Matrix placed = Matrix.CreateTranslation(-width / 2, -height / 2)
                * Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2);
            using (context.PushTransform(placed))
            {
                switch (Settings.VisualizerType)
                {
                    case PulseShapes.Round:
                        DrawSpokes(context, _levels[0].Values);
                        break;
                    case PulseShapes.Wave:
                        DrawWaves(context);
                        break;
                    case PulseShapes.Orb:
                        DrawOrb(context, _levels[0].Values);
                        break;
                    case PulseShapes.Mosaic:
                        DrawMosaic(context);
                        break;
                    default:
                        DrawBars(context, _levels[0].Values);
                        break;
                }
            }
        }

        private void DrawBars(DrawingContext context, IReadOnlyList<double> levels)
        {
            foreach (PulseBar bar in PulseGeometry.Bars(Settings, levels))
            {
                double corner = Math.Min(Settings.Rounding, Math.Min(bar.Width, bar.Height) / 2);
                context.DrawRectangle(
                    BandBrush(bar.Band, levels, bar.IsReflection ? ReflectionOpacity : 1),
                    null,
                    new RoundedRect(new Rect(bar.X, bar.Y, bar.Width, bar.Height), corner));
            }
        }

        private void DrawSpokes(DrawingContext context, IReadOnlyList<double> levels)
        {
            PenLineCap cap = PulsePreset.For(Settings.Style).RoundCaps ? PenLineCap.Round : PenLineCap.Flat;
            foreach (PulseSpoke spoke in PulseGeometry.Spokes(Settings, levels))
            {
                ImmutablePen pen = new(BandBrush(spoke.Band, levels, 1), Settings.BarWidth, lineCap: cap);
                context.DrawLine(pen, new Point(spoke.InnerX, spoke.InnerY), new Point(spoke.OuterX, spoke.OuterY));
            }
        }

        /// <summary>Layers that fade towards the bottom, each with a bright line along its top.</summary>
        private void DrawWaves(DrawingContext context)
        {
            (double width, double height) = PulseGeometry.Size(Settings);
            LinearGradientBrush fade = new()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.White, 0.6), new GradientStop(Color.FromArgb(30, 255, 255, 255), 1) },
            };
            using (context.PushOpacityMask(fade, new Rect(0, 0, width, height)))
            {
                for (int i = 0; i < _levels.Length; i++)
                {
                    PulseWaveLayer layer = PulseGeometry.WaveLayers[i];
                    List<Point> edge = [.. PulseGeometry.Wave(Settings, layer, _levels[i].Values).Select(p => new Point(p.X, p.Y))];
                    StreamGeometry crest = new();
                    using (StreamGeometryContext draw = crest.Open())
                    {
                        draw.BeginFigure(edge[0], isFilled: false);
                        Follow(draw, edge);
                        draw.EndFigure(isClosed: false);
                    }

                    StreamGeometry body = new();
                    using (StreamGeometryContext draw = body.Open())
                    {
                        draw.BeginFigure(new Point(0, height), isFilled: true);
                        draw.LineTo(edge[0]);
                        Follow(draw, edge);
                        draw.LineTo(new Point(width, height));
                        draw.EndFigure(isClosed: true);
                    }

                    context.DrawGeometry(Blend(layer.Opacity, new RelativePoint(1, 0, RelativeUnit.Relative)), null, body);
                    context.DrawGeometry(null, new Pen(Blend(1, new RelativePoint(1, 0, RelativeUnit.Relative)), 2.5), crest);
                }
            }

            static void Follow(StreamGeometryContext draw, List<Point> edge)
            {
                for (int p = 1; p < edge.Count; p++)
                {
                    draw.QuadraticBezierTo(edge[p - 1], (edge[p - 1] + edge[p]) / 2);
                }

                draw.LineTo(edge[^1]);
            }
        }

        private void DrawOrb(DrawingContext context, IReadOnlyList<double> levels)
        {
            foreach (PulseWaveLayer layer in PulseGeometry.OrbLayers)
            {
                List<Point> around = [.. PulseGeometry.Orb(Settings, layer, levels).Select(p => new Point(p.X, p.Y))];
                StreamGeometry shape = new();
                using (StreamGeometryContext draw = shape.Open())
                {
                    draw.BeginFigure((around[^1] + around[0]) / 2, isFilled: true);
                    for (int i = 0; i < around.Count; i++)
                    {
                        draw.QuadraticBezierTo(around[i], (around[i] + around[(i + 1) % around.Count]) / 2);
                    }

                    draw.EndFigure(isClosed: true);
                }

                context.DrawGeometry(Blend(layer.Opacity, new RelativePoint(1, 1, RelativeUnit.Relative)), null, shape);
            }
        }

        private void DrawMosaic(DrawingContext context)
        {
            using DrawingContext.PushedState? outline = RoundOff(context);
            foreach (PulseBox box in _mosaic!.Boxes())
            {
                double inset = Math.Min(Settings.Gap, Math.Min(box.Width, box.Height) * 0.5) / 2;
                Rect face = new Rect(box.X, box.Y, box.Width, box.Height).Deflate(inset);
                Color colour = ColorAt(box.Position);
                double shade = box.Shade + ((1 - box.Shade) * box.Energy);
                double solid = Settings.FadeWithLoudness ? FaintestBar + ((1 - FaintestBar) * box.Energy) : 1;
                context.DrawRectangle(
                    new ImmutableSolidColorBrush(Color.FromRgb((byte)(colour.R * shade), (byte)(colour.G * shade), (byte)(colour.B * shade)), solid),
                    null,
                    new RoundedRect(face, Math.Min(Settings.Rounding, Math.Min(face.Width, face.Height) / 2)));
            }
        }

        /// <summary>Rounds the corners of the whole drawing, or does nothing when they are all square.</summary>
        private DrawingContext.PushedState? RoundOff(DrawingContext context)
        {
            (double width, double height) = PulseGeometry.Size(Settings);
            double full = Math.Min(width, height) / 2 / PulseSettings.MaxCorner;
            RoundedRect outline = new(
                new Rect(0, 0, width, height),
                Settings.CornerTopLeft * full,
                Settings.CornerTopRight * full,
                Settings.CornerBottomRight * full,
                Settings.CornerBottomLeft * full);
            return outline.IsRounded ? context.PushClip(outline) : null;
        }

        /// <summary>The colours from the drawing's top left to <paramref name="end"/>.</summary>
        private LinearGradientBrush Blend(double opacity, RelativePoint end)
        {
            const int Steps = 12;
            LinearGradientBrush brush = new()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = end,
                Opacity = opacity,
            };
            for (int i = 0; i <= Steps; i++)
            {
                brush.GradientStops.Add(new GradientStop(ColorAt((double)i / Steps), (double)i / Steps));
            }

            return brush;
        }

        private ImmutableSolidColorBrush BandBrush(int band, IReadOnlyList<double> levels, double opacity)
        {
            double solid = Settings.FadeWithLoudness ? FaintestBar + ((1 - FaintestBar) * levels[band]) : 1;
            return new ImmutableSolidColorBrush(ColorAt((double)band / (levels.Count - 1)), solid * opacity);
        }

        private Color ColorAt(double position)
        {
            (byte r, byte g, byte b) = PulsePalettes.At(Settings, position, (_accent.R, _accent.G, _accent.B));
            return Color.FromRgb(r, g, b);
        }
    }
}
