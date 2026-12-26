namespace MosaicShell.Core.Services.Linux
{
    /// <summary>The battery from <c>/sys/class/power_supply</c> (see <see cref="PowerSupplyPolicy"/>).</summary>
    public sealed class SysfsBatteryService : IBatteryService
    {
        private const string Root = "/sys/class/power_supply";

        public BatteryStatus? Read()
        {
            try
            {
                return Directory.Exists(Root)
                    ? PowerSupplyPolicy.Read(Directory.EnumerateFileSystemEntries(Root).Select(p => Path.GetFileName(p)).Order(), ReadFile)
                    : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static string? ReadFile(string supply, string file)
        {
            string path = Path.Combine(Root, supply, file);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
    }
}
