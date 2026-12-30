using System.Globalization;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Modules.Canvas
{
    /// <summary>The figures Canvas shows, as it says them.</summary>
    public static class CanvasFigures
    {
        /// <summary>How far back Trend can look, in minutes.</summary>
        public static readonly IReadOnlyList<int> Spans = [1, 5, 15, 30, 60];

        public static string Span(int minutes)
        {
            return minutes switch
            {
                1 => "last minute",
                60 => "last hour",
                _ => $"last {minutes} minutes",
            };
        }

        /// <summary>From here on, in percent, a figure needs the user's attention.</summary>
        public const double High = 90;

        /// <summary>How full a drive is, in percent; 0 for one that does not say how large it is.</summary>
        public static double UsedPercent(DiskMetric disk)
        {
            return disk.TotalGb <= 0 ? 0 : Math.Clamp(100 * (1 - (disk.FreeGb / disk.TotalGb)), 0, 100);
        }

        public static string Percent(double percent)
        {
            return Math.Round(percent).ToString(CultureInfo.CurrentCulture) + "%";
        }

        public static string Free(DiskMetric disk)
        {
            return (disk.FreeGb >= 1000 ? Number(disk.FreeGb / 1000, "0.0") + " TB" : Number(disk.FreeGb, "0") + " GB") + " free";
        }

        public static string Memory(SystemMetricsSnapshot now)
        {
            return $"{Number(now.RamUsedGb, "0.0")} of {Number(now.RamTotalGb, "0")} GB";
        }

        /// <summary>How many of a bar's <paramref name="slashes"/> are lit; at least one, so that the bar has a start.</summary>
        public static int Lit(double percent, int slashes)
        {
            return Math.Clamp((int)Math.Round(slashes * percent / 100), 1, slashes);
        }

        private static string Number(double value, string format)
        {
            return value.ToString(format, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>A figure over the last hour.</summary>
    public sealed class FigureHistory
    {
        /// <summary>How many points a graph of it has, however long it looks back.</summary>
        public const int Points = 60;

        private const int LongestSeconds = 3600;
        private readonly Queue<(long Second, double Value)> _values = new();
        private long _newest;

        public void Add(DateTimeOffset now, double value)
        {
            long second = now.ToUnixTimeSeconds();
            if (second < _newest)
            {
                // The clock was set back, and the older values are in its future.
                _values.Clear();
            }

            _newest = second;
            _values.Enqueue((second, value));
            while (_newest - _values.Peek().Second >= LongestSeconds)
            {
                _ = _values.Dequeue();
            }
        }

        /// <summary>
        /// The last <paramref name="minutes"/>, oldest first: where each point is, from 0 at the start to 1 now, and the
        /// average of what it covers. A point covers the same seconds until it leaves, so the line slides and keeps its shape.
        /// </summary>
        public IReadOnlyList<(double At, double Value)> Last(int minutes)
        {
            long each = Math.Max(1, minutes * 60 / Points);
            long newest = _newest / each;
            return
            [
                .. _values.GroupBy(v => newest - (v.Second / each))
                    .Where(static g => g.Key < Points)
                    .Select(static g => (1 - (g.Key / (Points - 1.0)), g.Average(static v => v.Value))),
            ];
        }
    }
}
