using System.Globalization;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Modules.Slate
{
    /// <summary>What a line of Slate's text can say.</summary>
    public static class SlateLines
    {
        public const string None = "None";
        public const string Time = "Time";
        public const string Date = "Date";
        public const string Greeting = "Greeting";
        public const string Idle = "Idle";
        public const string Battery = "Battery";
    }

    /// <summary>What Slate's text is written from.</summary>
    /// <param name="Now">The local time.</param>
    /// <param name="Idle">How long nobody has used the computer.</param>
    /// <param name="Battery">Null on a computer without one.</param>
    public readonly record struct SlateMoment(DateTime Now, TimeSpan Idle, BatteryStatus? Battery);

    /// <summary>Slate's text: its lines, the clock's digits and the time in words.</summary>
    public static class SlateText
    {
        private static readonly string[] Units =
        [
            "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN", "ELEVEN", "TWELVE", "THIRTEEN",
            "FOURTEEN", "FIFTEEN", "SIXTEEN", "SEVENTEEN", "EIGHTEEN", "NINETEEN",
        ];

        private static readonly string[] Tens = ["", "", "TWENTY", "THIRTY", "FORTY", "FIFTY"];

        /// <summary>The text of a <see cref="SlateLines"/> line; empty when there is nothing to say.</summary>
        public static string Line(string kind, SlateMoment moment, bool twentyFourHour)
        {
            return kind switch
            {
                SlateLines.Time => moment.Now.ToString(twentyFourHour ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture),
                SlateLines.Date => moment.Now.ToString("dddd, MMMM d", CultureInfo.CurrentCulture),
                SlateLines.Greeting => Greeting(moment.Now.Hour),
                SlateLines.Idle => "Idle for " + Duration(moment.Idle),
                SlateLines.Battery when moment.Battery is BatteryStatus battery =>
                    $"Battery {battery.Percent}%{(battery.IsCharging ? ", charging" : "")}",
                _ => "",
            };
        }

        public static (string Hour, string Minute) HourAndMinute(DateTime now, bool twentyFourHour)
        {
            return (
                now.ToString(twentyFourHour ? "HH" : "%h", CultureInfo.InvariantCulture),
                now.ToString("mm", CultureInfo.InvariantCulture));
        }

        /// <summary>The time on a twelve-hour clock, as it is said: EIGHT FORTY, NINE OH FIVE, TWELVE O'CLOCK.</summary>
        public static (string Hour, string Minute) InWords(TimeOnly time)
        {
            string hour = Units[time.Hour % 12 == 0 ? 12 : time.Hour % 12];
            string minute = time.Minute switch
            {
                0 => "O'CLOCK",
                < 10 => "OH " + Units[time.Minute],
                < 20 => Units[time.Minute],
                _ when time.Minute % 10 == 0 => Tens[time.Minute / 10],
                _ => $"{Tens[time.Minute / 10]}-{Units[time.Minute % 10]}",
            };
            return (hour, minute);
        }

        private static string Greeting(int hour)
        {
            return hour switch
            {
                < 5 or >= 22 => "Good night",
                < 12 => "Good morning",
                < 18 => "Good afternoon",
                _ => "Good evening",
            };
        }

        private static string Duration(TimeSpan idle)
        {
            int hours = (int)idle.TotalHours;
            int minutes = idle.Minutes;
            return (hours, minutes) switch
            {
                (0, 0) => "less than a minute",
                (0, _) => Counted(minutes, "minute"),
                (_, 0) => Counted(hours, "hour"),
                _ => $"{Counted(hours, "hour")} {Counted(minutes, "minute")}",
            };
        }

        private static string Counted(int count, string unit)
        {
            return $"{count} {unit}{(count == 1 ? "" : "s")}";
        }
    }
}
