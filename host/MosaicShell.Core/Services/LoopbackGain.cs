namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Undoes the output's volume in recorded sound. Where the device has no volume control of its own, Windows turns the
    /// sound down before a loopback recorder hears it, so at a low volume loud music records as near silence.
    /// </summary>
    public static class LoopbackGain
    {
        /// <summary>The lowest volume Windows outputs offer; anything below it is made up for no further.</summary>
        private const float LowestDb = -96;

        /// <param name="volumeDb">The output's volume in decibels, 0 at full.</param>
        /// <param name="volumeInHardware">True when the device applies the volume, after the recorder has heard the sound.</param>
        public static float For(float volumeDb, bool volumeInHardware)
        {
            return volumeInHardware || float.IsNaN(volumeDb)
                ? 1
                : MathF.Pow(10, -Math.Clamp(volumeDb, LowestDb, 0) / 20);
        }
    }
}
