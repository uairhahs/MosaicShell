using System.Globalization;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Modules.Canvas
{
    /// <summary>The figures Canvas shows, as it says them.</summary>
    public static class CanvasFigures
    {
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

    /// <summary>The newest values of a figure, oldest first.</summary>
    public sealed class FigureHistory(int length)
    {
        private readonly Queue<double> _values = new(length);

        public int Length => length;

        public IReadOnlyCollection<double> Values => _values;

        public void Add(double value)
        {
            if (_values.Count == length)
            {
                _ = _values.Dequeue();
            }

            _values.Enqueue(value);
        }
    }
}
