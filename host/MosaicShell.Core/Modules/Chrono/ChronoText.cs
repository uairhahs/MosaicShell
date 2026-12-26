using System.Globalization;
using MosaicShell.Core.Modules.Slate;

namespace MosaicShell.Core.Modules.Chrono
{
    /// <summary>What Chrono's clocks say.</summary>
    public static class ChronoText
    {
        /// <summary>Two digits each, so a clock keeps its shape.</summary>
        public static (string Hour, string Minute) Digits(DateTime now, bool twentyFourHour)
        {
            return (
                now.ToString(twentyFourHour ? "HH" : "hh", CultureInfo.InvariantCulture),
                now.ToString("mm", CultureInfo.InvariantCulture));
        }

        /// <summary>The time in words: eleven Fifty-five.</summary>
        public static (string Hour, string Minute) Words(DateTime now)
        {
            (string hour, string minute) = SlateText.InWords(TimeOnly.FromDateTime(now));
            return (hour.ToLowerInvariant(), minute[0] + minute[1..].ToLowerInvariant());
        }
    }
}
