using System.Text.Json;

namespace MosaicShell.Core.Modules.Inlay
{
    /// <summary>
    /// How often and how lately each result was used. Kept in one file on this computer, and only while
    /// <paramref name="learns"/>: otherwise nothing is counted and the file goes.
    /// </summary>
    public sealed class PaletteUsage(TimeProvider clock, bool learns)
    {
        private const int Most = 200;
        private static readonly TimeSpan HalfLife = TimeSpan.FromDays(14);

        private readonly Dictionary<string, Use> _uses = learns ? Read() : Forget();

        public static string StorePath => Path.Combine(AppPaths.ConfigDirectory, "inlay-used.json");

        /// <summary>From 0 to 1.9: how many steps of the ranking use is worth.</summary>
        public double Boost(string key)
        {
            return _uses.TryGetValue(key, out Use? use) ? Math.Min(1.9, 0.6 * Math.Log2(1 + Now(use))) : 0;
        }

        public IEnumerable<string> Latest()
        {
            return _uses.OrderByDescending(u => u.Value.Last).Select(u => u.Key);
        }

        public void Count(string key)
        {
            if (!learns)
            {
                return;
            }

            _uses[key] = new Use(1 + (_uses.TryGetValue(key, out Use? before) ? Now(before) : 0), clock.GetUtcNow());
            foreach (string old in Latest().Skip(Most).ToList())
            {
                _ = _uses.Remove(old);
            }

            AppPaths.EnsureLayout();
            File.WriteAllText(StorePath, JsonSerializer.Serialize(_uses));
        }

        /// <summary>Old use counts for less and less.</summary>
        private double Now(Use use)
        {
            return use.Times * Math.Pow(0.5, Math.Max(0, (clock.GetUtcNow() - use.Last) / HalfLife));
        }

        private static Dictionary<string, Use> Read()
        {
            try
            {
                return File.Exists(StorePath) ? JsonSerializer.Deserialize<Dictionary<string, Use>>(File.ReadAllText(StorePath)) ?? [] : [];
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return [];
            }
        }

        private static Dictionary<string, Use> Forget()
        {
            try
            {
                File.Delete(StorePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // It goes the next time.
            }

            return [];
        }

        private sealed record Use(double Times, DateTimeOffset Last);
    }
}
