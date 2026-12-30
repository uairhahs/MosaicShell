using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Canvas;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The processor, the memory and the drives, in one of <see cref="CanvasLook"/>'s styles.</summary>
    public sealed class CanvasTileView : CardTileView<CanvasSettings>
    {
        private const int Slashes = 24;
        private const double GraphWidth = 232;

        private readonly ISystemMetricsService _metrics;
        private readonly ISystemAccent _accent;
        private readonly TimeProvider _clock;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly FigureHistory _cpu = new();
        private readonly FigureHistory _memory = new();

        /// <summary>What to do with each new sample; made again with the drawing.</summary>
        private readonly List<Action> _updates = [];
        private SystemMetricsSnapshot _now;
        private CardInk _ink;

        public CanvasTileView(ISystemMetricsService metrics, ISystemAccent accent, TimeProvider clock)
            : base(ModuleIds.Canvas)
        {
            (_metrics, _accent, _clock) = (metrics, accent, clock);
            _ink = CardInk.For(accent, light: false);
            _now = metrics.Sample();
            Remember();
            _timer.Tick += (_, _) => Tick();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        private void Tick()
        {
            IEnumerable<string> drives = _now.Disks.Select(d => d.Name);
            _now = _metrics.Sample();
            Remember();
            if (_now.Disks.Select(d => d.Name).SequenceEqual(drives))
            {
                _updates.ForEach(static update => update());
            }
            else
            {
                Redraw();
            }
        }

        private void Remember()
        {
            DateTimeOffset now = _clock.GetUtcNow();
            _cpu.Add(now, _now.CpuPercent);
            _memory.Add(now, _now.RamUsedPercent);
        }

        protected override Control Draw()
        {
            _updates.Clear();
            _ink = CardInk.For(_accent, light: false);
            Control drawing = (Settings.Style, Settings.Compact) switch
            {
                (CanvasLook.Plain, _) => Plain(),
                (_, true) => Strip(),
                (CanvasLook.Text, _) => List(),
                _ => Trends(),
            };
            _updates.ForEach(static update => update());
            // An empty part has to feel the pointer too, for the widget to be moved by it.
            return new Border { Background = Brushes.Transparent, Child = drawing };
        }

        private TextBlock Live(TextBlock text, Func<string> say, Func<double>? percent = null)
        {
            IBrush calm = text.Foreground!;
            _updates.Add(() =>
            {
                text.Text = say();
                text.Foreground = percent?.Invoke() >= CanvasFigures.High ? CardInk.Warning : calm;
            });
            return text;
        }

        private double Cpu()
        {
            return _now.CpuPercent;
        }

        private double Memory()
        {
            return _now.RamUsedPercent;
        }

        private DiskMetric Drive(int index)
        {
            return _now.Disks[index];
        }

        private StackPanel Trends()
        {
            StackPanel stack = new() { Width = GraphWidth, Margin = new Thickness(24, 20, 24, 22), Spacing = 18 };
            if (Settings.ShowHost)
            {
                stack.Children.Add(Live(CardInk.Write(14, _ink.Text, FontWeight.Medium), () => _now.MachineName));
            }

            if (Settings.ShowCpu)
            {
                stack.Children.Add(Trend("CPU", _cpu, Cpu, () => CanvasFigures.Span(Settings.Minutes)));
            }

            if (Settings.ShowRam)
            {
                stack.Children.Add(Trend("Memory", _memory, Memory, () => CanvasFigures.Memory(_now)));
            }

            for (int i = 0; Settings.ShowDisk && i < _now.Disks.Count; i++)
            {
                int drive = i;
                double Used()
                {
                    return CanvasFigures.UsedPercent(Drive(drive));
                }

                ShareLine line = new() { Rest = _ink.Rest, Margin = new Thickness(0, 6, 0, 0) };
                _updates.Add(() => line.Show(Used() / 100, Used() >= CanvasFigures.High ? CardInk.Warning : _ink.Quiet));
                stack.Children.Add(new StackPanel
                {
                    Children =
                    {
                        Apart(CardInk.Write(13, _ink.Quiet, text: Drive(drive).Name), Live(CardInk.Write(13, _ink.Quiet), () => CanvasFigures.Free(Drive(drive)), Used)),
                        line,
                    },
                });
            }

            return stack;
        }

        private StackPanel Trend(string name, FigureHistory history, Func<double> percent, Func<string> detail)
        {
            TrendGraph graph = new(history, Settings.Minutes) { Width = GraphWidth, Height = 40, Margin = new Thickness(0, 4, 0, 0) };
            _updates.Add(() => graph.Show(percent() >= CanvasFigures.High ? CardInk.Warning : _ink.Accent));
            TextBlock figure = Live(CardInk.Write(34, _ink.Text, FontWeight.Light), () => CanvasFigures.Percent(percent()), percent);
            figure.LetterSpacing = -1;
            TextBlock side = Live(CardInk.Write(13, _ink.Quiet), detail);
            side.Margin = new Thickness(0, 0, 0, 6);
            return new StackPanel { Children = { CardInk.Write(13, _ink.Quiet, text: name), Apart(figure, side), graph } };
        }

        private StackPanel List()
        {
            StackPanel stack = new() { Width = GraphWidth, Margin = new Thickness(24, 20, 24, 14) };
            if (Settings.ShowHost)
            {
                TextBlock host = Live(CardInk.Write(20, _ink.Text, FontWeight.Light), () => _now.MachineName);
                host.Margin = new Thickness(0, 0, 0, 10);
                stack.Children.Add(host);
            }

            void Row(string name, Func<string> detail, Func<string> value, Func<double> percent, double size)
            {
                if (stack.Children.Count > 0)
                {
                    stack.Children.Add(_ink.Line());
                }

                TextBlock figure = Live(CardInk.Write(size, _ink.Text, FontWeight.Light), value, percent);
                TextBlock side = Live(CardInk.Write(13, _ink.Quiet), detail);
                side.VerticalAlignment = figure.VerticalAlignment = VerticalAlignment.Center;
                Grid row = Apart(CardInk.Write(14, _ink.Quiet, text: name), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { side, figure } });
                foreach (Control part in row.Children)
                {
                    part.VerticalAlignment = VerticalAlignment.Center;
                }

                (row.Height, row.Margin) = (30, new Thickness(0, 8));
                stack.Children.Add(row);
            }

            if (Settings.ShowCpu)
            {
                Row("CPU", static () => "", () => CanvasFigures.Percent(Cpu()), Cpu, 24);
            }

            if (Settings.ShowRam)
            {
                Row("Memory", () => CanvasFigures.Memory(_now), () => CanvasFigures.Percent(Memory()), Memory, 24);
            }

            for (int i = 0; Settings.ShowDisk && i < _now.Disks.Count; i++)
            {
                int drive = i;
                Row(Drive(drive).Name, static () => "", () => CanvasFigures.Free(Drive(drive)), () => CanvasFigures.UsedPercent(Drive(drive)), 15);
            }

            return stack;
        }

        /// <summary>One line of figures.</summary>
        private StackPanel Strip()
        {
            StackPanel strip = new() { Orientation = Orientation.Horizontal, Spacing = 22, Margin = new Thickness(18, 11) };
            void Figure(string name, Func<string> value, Func<double> percent)
            {
                strip.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children = { CardInk.Write(14, _ink.Quiet, text: name), Live(CardInk.Write(14, _ink.Text, FontWeight.Medium), value, percent) },
                });
            }

            if (Settings.ShowCpu)
            {
                Figure("CPU", () => CanvasFigures.Percent(Cpu()), Cpu);
            }

            if (Settings.ShowRam)
            {
                Figure("Memory", () => CanvasFigures.Percent(Memory()), Memory);
            }

            for (int i = 0; Settings.ShowDisk && i < _now.Disks.Count; i++)
            {
                int drive = i;
                Figure(Drive(drive).Name, () => CanvasFigures.Free(Drive(drive)), () => CanvasFigures.UsedPercent(Drive(drive)));
            }

            return strip;
        }

        private StackPanel Plain()
        {
            HorizontalAlignment side = Settings.AlignRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            StackPanel stack = new() { Margin = new Thickness(20, 16, 20, 18) };
            TextBlock Mono(double size, IBrush colour, FontWeight weight = FontWeight.Normal)
            {
                TextBlock text = CardInk.Write(size, colour, weight);
                (text.FontFamily, text.HorizontalAlignment) = (TesseraChrome.MonoFont, side);
                return text;
            }

            string[] names = [.. _now.Disks.Select(d => d.Name)];
            int label = Settings.ShowDisk ? Math.Clamp(names.Append("RAM").Max(n => n.Length), 3, 12) + 1 : 4;
            if (Settings.ShowHost && !Settings.Compact)
            {
                stack.Children.Add(Live(Mono(25, _ink.Text, FontWeight.Medium), () => _now.MachineName));
                stack.Children.Add(Live(Mono(15, _ink.Quiet), () =>
                {
                    DateTime now = _clock.GetLocalNow().DateTime;
                    return now.ToString("t", CultureInfo.CurrentCulture) + " - " + now.ToString("ddd, d MMM", CultureInfo.CurrentCulture);
                }));
            }

            void Bar(string name, Func<double> percent, Func<string>? detail)
            {
                TextBlock bar = Mono(15, _ink.Text);
                bar.Margin = new Thickness(0, stack.Children.Count == 0 ? 0 : 11, 0, 0);
                Run lit = new(), rest = new() { Foreground = _ink.Rest }, figure = new();
                bar.Inlines = [new Run(Fit(name, label)), lit, rest, figure];
                _updates.Add(() =>
                {
                    int on = CanvasFigures.Lit(percent(), Slashes);
                    lit.Text = new string('/', on);
                    rest.Text = new string('/', Slashes - on);
                    figure.Text = CanvasFigures.Percent(percent()).PadLeft(5);
                    lit.Foreground = figure.Foreground = percent() >= CanvasFigures.High ? CardInk.Warning : _ink.Text;
                });
                stack.Children.Add(bar);
                if (detail is not null && !Settings.Compact)
                {
                    stack.Children.Add(Live(Mono(15, _ink.Quiet), () => Settings.AlignRight ? detail() : new string(' ', label) + detail()));
                }
            }

            if (Settings.ShowCpu)
            {
                Bar("CPU", Cpu, null);
            }

            if (Settings.ShowRam)
            {
                Bar("RAM", Memory, () => CanvasFigures.Memory(_now));
            }

            for (int i = 0; Settings.ShowDisk && i < names.Length; i++)
            {
                int drive = i;
                Bar(names[drive], () => CanvasFigures.UsedPercent(Drive(drive)), () => CanvasFigures.Free(Drive(drive)));
            }

            return stack;
        }

        private static string Fit(string name, int length)
        {
            return name.Length < length ? name.PadRight(length) : name[..(length - 2)] + "… ";
        }

        private static Grid Apart(Control left, Control right)
        {
            (left.HorizontalAlignment, right.HorizontalAlignment) = (HorizontalAlignment.Left, HorizontalAlignment.Right);
            right.VerticalAlignment = VerticalAlignment.Bottom;
            return new Grid { Children = { left, right } };
        }
    }

    /// <summary>A figure's last <paramref name="minutes"/>, from 0 to 100%, with the newest value at the right.</summary>
    internal sealed class TrendGraph(FigureHistory history, int minutes) : Control
    {
        private const double Edge = 3;
        private IBrush _colour = Brushes.White;

        public void Show(IBrush colour)
        {
            _colour = colour;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            IReadOnlyList<(double At, double Value)> values = history.Last(minutes);
            Point At(int i)
            {
                return new(Bounds.Width * values[i].At, Bounds.Height - Edge - (Math.Clamp(values[i].Value, 0, 100) / 100 * (Bounds.Height - (2 * Edge))));
            }

            StreamGeometry Path(bool closed)
            {
                StreamGeometry path = new();
                using StreamGeometryContext line = path.Open();
                line.BeginFigure(At(0), closed);
                for (int i = 1; i < values.Count; i++)
                {
                    (Point from, Point to) = (At(i - 1), At(i));
                    double middle = (from.X + to.X) / 2;
                    line.CubicBezierTo(new Point(middle, from.Y), new Point(middle, to.Y), to);
                }

                if (closed)
                {
                    line.LineTo(new Point(Bounds.Width, Bounds.Height));
                    line.LineTo(new Point(At(0).X, Bounds.Height));
                }

                line.EndFigure(closed);
                return path;
            }

            Color colour = ((ISolidColorBrush)_colour).Color;
            LinearGradientBrush shade = new()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
                EndPoint = new RelativePoint(0, Bounds.Height, RelativeUnit.Absolute),
                GradientStops = { new GradientStop(new Color(56, colour.R, colour.G, colour.B), 0), new GradientStop(new Color(0, colour.R, colour.G, colour.B), 1) },
            };
            if (values.Count > 1)
            {
                context.DrawGeometry(shade, null, Path(closed: true));
                context.DrawGeometry(null, new Pen(_colour, 1.5, lineJoin: PenLineJoin.Round), Path(closed: false));
            }

            context.DrawEllipse(_colour, null, At(values.Count - 1), 2.5, 2.5);
        }
    }
}
