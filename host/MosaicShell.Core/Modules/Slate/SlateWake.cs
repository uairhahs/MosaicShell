namespace MosaicShell.Core.Modules.Slate
{
    /// <summary>
    /// Decides when someone is back. Keys and clicks on Slate's own windows always count; this covers the rest: a pointer
    /// that really moved, and input the desktop saw while Slate had no keyboard focus.
    /// </summary>
    public sealed class SlateWake
    {
        /// <summary>A new window reports where the pointer already is, and a nudged desk moves it a little.</summary>
        private const double PointerSlack = 12;

        /// <summary>Below this the last input may be the shortcut that opened Slate, or its keys being let go.</summary>
        private static readonly TimeSpan Settled = TimeSpan.FromSeconds(1);

        private (double X, double Y)? _pointer;
        private TimeSpan _idle;

        /// <summary>
        /// Takes the desktop's idle time; true once it drops after a quiet time. A desktop that knows none reads zero and
        /// never wakes Slate this way.
        /// </summary>
        public bool Woke(TimeSpan idle)
        {
            bool woke = _idle >= Settled && idle < _idle;
            _idle = idle;
            return woke;
        }

        /// <summary>
        /// Takes a pointer position. In the first second it only learns where the pointer rests, so the hand that
        /// clicked "Show it on screen" does not close Slate at once.
        /// </summary>
        public bool PointerWoke(double x, double y, TimeSpan shown)
        {
            if (_pointer is null || shown < Settled)
            {
                _pointer = (x, y);
            }

            return Math.Abs(x - _pointer.Value.X) > PointerSlack || Math.Abs(y - _pointer.Value.Y) > PointerSlack;
        }
    }

    /// <summary>Which screens show the clock; Slate's background covers every one.</summary>
    public static class SlateScreens
    {
        public const string Main = "1";
        public const string Second = "2";
        public const string Third = "3";
        public const string Every = "All";

        /// <param name="clockOn">One of the constants above.</param>
        /// <param name="screen">Counted from 0, the main screen first.</param>
        /// <param name="screens">How many there are; a choice past the last one is the last one.</param>
        public static bool HasClock(string clockOn, int screen, int screens)
        {
            int chosen = int.TryParse(clockOn, out int number) ? Math.Clamp(number, 1, Math.Max(1, screens)) : 1;
            return clockOn == Every || screen == chosen - 1;
        }
    }
}
