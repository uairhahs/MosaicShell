using System.Globalization;

namespace MosaicShell.Core.Services
{
    /// <param name="Percent">0 to 100.</param>
    /// <param name="IsCharging">True while it takes charge.</param>
    public sealed record BatteryStatus(int Percent, bool IsCharging);

    public interface IBatteryService
    {
        /// <summary>The computer's battery now, or null without one.</summary>
        BatteryStatus? Read();
    }

    public sealed class NoBatteryService : IBatteryService
    {
        public BatteryStatus? Read()
        {
            return null;
        }
    }

    /// <summary>Picks the computer's own battery out of Linux's power supplies.</summary>
    public static class PowerSupplyPolicy
    {
        /// <param name="supplies">The names under <c>/sys/class/power_supply</c>.</param>
        /// <param name="read">Reads a file of a supply, or null when it has none.</param>
        public static BatteryStatus? Read(IEnumerable<string> supplies, Func<string, string, string?> read)
        {
            foreach (string supply in supplies)
            {
                // Scope "Device" is a mouse, keyboard or headset.
                if (read(supply, "type")?.Trim() == "Battery"
                    && read(supply, "scope")?.Trim() != "Device"
                    && int.TryParse(read(supply, "capacity")?.Trim(), CultureInfo.InvariantCulture, out int percent))
                {
                    return new BatteryStatus(Math.Clamp(percent, 0, 100), read(supply, "status")?.Trim() == "Charging");
                }
            }

            return null;
        }
    }
}
