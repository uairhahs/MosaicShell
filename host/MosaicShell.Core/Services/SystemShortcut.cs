namespace MosaicShell.Core.Services
{
    /// <summary>What to do with a key press that a keyboard hook sees before the system.</summary>
    public enum HookedPress
    {
        /// <summary>Not ours: the system and the apps get it.</summary>
        Pass,

        /// <summary>Part of a press that was taken: nobody else gets it.</summary>
        Swallow,

        /// <summary>The shortcut: nobody else gets it, and what it is for runs once.</summary>
        Fire,
    }

    /// <summary>
    /// One shortcut the system keeps for itself, taken from the key presses a hook sees. The whole press is kept from the
    /// system, repeats and release included. Kept pure so it is tested on every OS.
    /// </summary>
    public sealed class SystemShortcut(ModifierKeys modifiers, int virtualKey)
    {
        /// <summary>Longer than the slowest key repeat. A release the hook never saw must not swallow the next press.</summary>
        private const uint LongestRepeatMs = 1100;

        private bool _taken;
        private uint _lastDown;

        /// <summary>The virtual key it is on.</summary>
        public int Key { get; } = virtualKey;

        /// <param name="key">The virtual key.</param>
        /// <param name="down">Pressed or repeating, not released.</param>
        /// <param name="held">The modifiers held now.</param>
        /// <param name="time">Milliseconds, from a clock that may wrap around.</param>
        public HookedPress OnKey(int key, bool down, ModifierKeys held, uint time)
        {
            if (key != Key)
            {
                return HookedPress.Pass;
            }

            bool taken = _taken;
            if (!down)
            {
                _taken = false;
                return taken ? HookedPress.Swallow : HookedPress.Pass;
            }

            bool repeats = taken && unchecked(time - _lastDown) < LongestRepeatMs;
            _lastDown = time;
            _taken = repeats || held == modifiers;
            return repeats ? HookedPress.Swallow : _taken ? HookedPress.Fire : HookedPress.Pass;
        }
    }
}
