namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Pure helpers for Caps/Num/Scroll detection.
    /// </summary>
    public static class LockKeyInputPolicy
    {
        public const int VkCapital = 0x14;
        public const int VkNumlock = 0x90;
        public const int VkScroll = 0x91;

        /// <summary>Low bit of GetKeyState / keyboard state for Caps/Num/Scroll = toggled on.</summary>
        public static bool IsToggleBitOn(short keyState)
        {
            return (keyState & 1) != 0;
        }
    }
}
