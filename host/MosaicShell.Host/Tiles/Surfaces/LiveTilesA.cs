using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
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

    public sealed class CanvasTileView : UserControl
    {
        private readonly ISystemMetricsService _metrics;
        private readonly CanvasSettings _settings;
        private readonly TextBlock _cpu = Val();
        private readonly TextBlock _ram = Val();
        private readonly TextBlock _disk = Val();
        private readonly TextBlock _host = Val();
        private readonly DispatcherTimer _timer;

        public CanvasTileView(ISystemMetricsService metrics)
        {
            _metrics = metrics;
            _settings = ModuleSettingsStore.Load("Canvas", () => new CanvasSettings());
            bool compact = _settings.Style.Equals("Compact", StringComparison.OrdinalIgnoreCase);
            StackPanel stack = new() { Spacing = compact ? 4 : 8 };
            if (_settings.ShowHost) { stack.Children.Add(Label("HOST", compact)); stack.Children.Add(_host); }
            if (_settings.ShowCpu) { stack.Children.Add(Label("CPU", compact)); stack.Children.Add(_cpu); }
            if (_settings.ShowRam) { stack.Children.Add(Label("MEMORY", compact)); stack.Children.Add(_ram); }
            if (_settings.ShowDisk) { stack.Children.Add(Label("DISK", compact)); stack.Children.Add(_disk); }

            Content = stack;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
            Tick();
            DetachedFromVisualTree += (_, _) => _timer.Stop();
        }

        private void Tick()
        {
            SystemMetricsSnapshot s = _metrics.Sample();
            _host.Text = s.MachineName;
            _cpu.Text = $"{s.CpuPercent:0.0}%";
            _ram.Text = $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB ({s.RamUsedPercent:0.0}%)";
            _disk.Text = string.Join("\n", s.Disks.Select(d => $"{d.Name} {d.FreeGb:0.0}G free"));
        }

        private static TextBlock Label(string t, bool compact)
        {
            return new()
            {
                Text = t,
                FontSize = compact ? 9 : 10,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextTertiary),
                LetterSpacing = 1.2
            };
        }

        private static TextBlock Val()
        {
            return new()
            {
                FontSize = 18,
                FontWeight = FontWeight.SemiBold,
                Foreground = ThemeTokens.Brush(ThemeTokens.TextPrimary),
                TextWrapping = TextWrapping.Wrap
            };
        }
    }
}
