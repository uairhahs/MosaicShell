using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A widget drawn straight onto the desktop: no card behind it, and the window takes the size it asks for.</summary>
    public interface IFramelessTile
    {
        /// <summary>The size to draw at when there is room for it.</summary>
        Size FullSize { get; }

        /// <summary>The user resized the window and left this much room: ask for a size that fits it from now on.</summary>
        void FitTo(Size room);
    }

    /// <summary>
    /// The audio visualizer. It reads the sound of the default output about thirty times a second and draws what
    /// <see cref="PulseGeometry"/> lays out. Saved settings show at once.
    /// </summary>
    public sealed class PulseTileView : Control, IFramelessTile
    {
        private const double TickMs = 33;

        /// <summary>How solid a fading bar is in silence, so the widget can still be found.</summary>
        private const double FaintestBar = 0.1;

        private const double ReflectionOpacity = 0.35;

        private readonly IAudioLevelService _sound;
        private readonly IMediaSessionService _media;
        private readonly ISystemAccent _systemAccent;
        private readonly AudioSpectrum _spectrum = new();
        private readonly float[] _samples = new float[AudioSpectrum.Size];
        private readonly DispatcherTimer _timer;
        private PulseSettings _settings = new();
        private PulseLevels[] _levels = [];
        private bool _isHidden;
        private (byte A, byte R, byte G, byte B) _accent;
        private long _tickedAt;

        public PulseTileView(IAudioLevelService sound, IMediaSessionService media, ISystemAccent systemAccent)
        {
            _sound = sound;
            _media = media;
            _systemAccent = systemAccent;
            _accent = systemAccent.Current;
            LoadSettings();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(TickMs) };
            _timer.Tick += (_, _) => Tick();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            ModuleSettingsStore.Saved += OnSettingsSaved;
            _tickedAt = Environment.TickCount64;
            _sound.Start();
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ModuleSettingsStore.Saved -= OnSettingsSaved;
            _timer.Stop();
            _sound.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        private void OnSettingsSaved(string moduleId)
        {
            if (moduleId == ModuleIds.Pulse)
            {
                Dispatcher.UIThread.Post(LoadSettings);
            }
        }

        private void LoadSettings()
        {
            _settings = ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings());
            _levels = _settings.VisualizerType == PulseShapes.Wave
                ? [.. PulseGeometry.WaveLayers.Select(l => new PulseLevels(_settings.Bands * l.BandFactor))]
                : [new PulseLevels(_settings.Bands)];
            InvalidateMeasure();
            InvalidateVisual();
        }

        public Size FullSize
        {
            get
            {
                (double width, double height) = PulseGeometry.TiltedSize(_settings);
                return new Size(width, height) * (_settings.Scale / 100.0);
            }
        }

        public void FitTo(Size room)
        {
            _settings = ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings());
            _settings.Scale = PulseGeometry.ScaleToFit(_settings, room.Width, room.Height);
            InvalidateMeasure();
            ModuleSettingsStore.Save(ModuleIds.Pulse, _settings);
        }

        private void Tick()
        {
            long now = Environment.TickCount64;
            double elapsed = now - _tickedAt;
            _tickedAt = now;
            bool hidden = _settings.OnlyWhilePlaying && _media.Current?.IsPlaying != true;
            double before = Loudness();
            _sound.CopyLatest(_samples);
            _spectrum.Analyze(_samples);
            foreach (PulseLevels levels in _levels)
            {
                levels.Update(_spectrum, _sound.SampleRate, _settings, elapsed);
            }

            // Silence looks the same every time; draw it once, and again when the system accent changes.
            (byte A, byte R, byte G, byte B) accent = _systemAccent.Current;
            if (hidden != _isHidden || accent != _accent || (!hidden && (before > 0 || Loudness() > 0)))
            {
                _isHidden = hidden;
                _accent = accent;
                InvalidateVisual();
            }
        }

        private double Loudness()
        {
            return _levels.Max(l => l.Values.Max());
        }

        /// <summary>The size of the drawing at its scale, shrunk in proportion when there is less room.</summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            (double width, double height) = PulseGeometry.TiltedSize(_settings);
            double fit = Math.Min(_settings.Scale / 100.0, Math.Min(availableSize.Width / width, availableSize.Height / height));
            return new Size(width * fit, height * fit);
        }

        public override void Render(DrawingContext context)
        {
            // Without a fill the empty space between the bars would let clicks through to the desktop.
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            if (_isHidden)
            {
                return;
            }

            (double width, double height) = PulseGeometry.Size(_settings);
            (double boxWidth, double boxHeight) = PulseGeometry.TiltedSize(_settings);
            double fit = Math.Min(Bounds.Width / boxWidth, Bounds.Height / boxHeight);
            Matrix placed = Matrix.CreateTranslation(-width / 2, -height / 2)
                * Matrix.CreateRotation(PulseGeometry.Tilt(_settings) * Math.PI / 180)
                * Matrix.CreateScale(fit, fit)
                * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2);
            using (context.PushTransform(placed))
            {
                switch (_settings.VisualizerType)
                {
                    case PulseShapes.Round:
                        DrawSpokes(context, _levels[0].Values);
                        break;
                    case PulseShapes.Wave:
                        DrawWaves(context);
                        break;
                    default:
                        DrawBars(context, _levels[0].Values);
                        break;
                }
            }
        }

        private void DrawBars(DrawingContext context, IReadOnlyList<double> levels)
        {
            foreach (PulseBar bar in PulseGeometry.Bars(_settings, levels))
            {
                double corner = Math.Min(_settings.Rounding, Math.Min(bar.Width, bar.Height) / 2);
                context.DrawRectangle(
                    BandBrush(bar.Band, levels, bar.IsReflection ? ReflectionOpacity : 1),
                    null,
                    new RoundedRect(new Rect(bar.X, bar.Y, bar.Width, bar.Height), corner));
            }
        }

        private void DrawSpokes(DrawingContext context, IReadOnlyList<double> levels)
        {
            PenLineCap cap = PulsePreset.For(_settings.Style).RoundCaps ? PenLineCap.Round : PenLineCap.Flat;
            foreach (PulseSpoke spoke in PulseGeometry.Spokes(_settings, levels))
            {
                ImmutablePen pen = new(BandBrush(spoke.Band, levels, 1), _settings.BarWidth, lineCap: cap);
                context.DrawLine(pen, new Point(spoke.InnerX, spoke.InnerY), new Point(spoke.OuterX, spoke.OuterY));
            }
        }

        private void DrawWaves(DrawingContext context)
        {
            (double width, double height) = PulseGeometry.Size(_settings);
            for (int i = 0; i < _levels.Length; i++)
            {
                PulseWaveLayer layer = PulseGeometry.WaveLayers[i];
                List<Point> edge = [.. PulseGeometry.Wave(_settings, layer, _levels[i].Values).Select(p => new Point(p.X, p.Y))];
                StreamGeometry shape = new();
                using (StreamGeometryContext draw = shape.Open())
                {
                    draw.BeginFigure(new Point(0, height), isFilled: true);
                    draw.LineTo(edge[0]);
                    for (int p = 1; p < edge.Count; p++)
                    {
                        draw.QuadraticBezierTo(edge[p - 1], (edge[p - 1] + edge[p]) / 2);
                    }

                    draw.LineTo(edge[^1]);
                    draw.LineTo(new Point(width, height));
                    draw.EndFigure(isClosed: true);
                }

                context.DrawGeometry(WaveBrush(layer.Opacity), null, shape);
            }
        }

        private LinearGradientBrush WaveBrush(double opacity)
        {
            const int Steps = 12;
            LinearGradientBrush brush = new()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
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
            double solid = _settings.FadeWithLoudness ? FaintestBar + ((1 - FaintestBar) * levels[band]) : 1;
            return new ImmutableSolidColorBrush(ColorAt((double)band / (levels.Count - 1)), solid * opacity);
        }

        private Color ColorAt(double position)
        {
            (byte r, byte g, byte b) = PulsePalettes.At(_settings, position, (_accent.R, _accent.G, _accent.B));
            return Color.FromRgb(r, g, b);
        }
    }
}
