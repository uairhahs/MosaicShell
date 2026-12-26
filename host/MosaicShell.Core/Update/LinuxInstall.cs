using System.Diagnostics;

namespace MosaicShell.Core.Update
{
    /// <summary>
    /// A copy that the install script put in place, updated by the script that came with it: no script is downloaded. The
    /// script checks the release's checksum, replaces the install, and starts MosaicShell again.
    /// </summary>
    public sealed record LinuxInstall(string Script, string Prefix)
    {
        private const string ErrorMark = "error: ";

        public static string LogPath => Path.Combine(HostUpdatePolicy.CacheDirectory, "update.log");

        /// <summary>The install the Host in <paramref name="hostDirectory"/> belongs to; null for a build run from elsewhere.</summary>
        public static LinuxInstall? Find(string hostDirectory)
        {
            DirectoryInfo? app = new DirectoryInfo(Path.TrimEndingDirectorySeparator(hostDirectory)).Parent;
            if (app is not { Name: "mosaicshell", Parent: { Name: "lib", Parent: { } prefix } })
            {
                return null;
            }

            string script = Path.Combine(app.FullName, "share", "mosaicist.sh");
            return File.Exists(script) ? new LinuxInstall(script, prefix.FullName) : null;
        }

        /// <summary>
        /// Writes to a file, not a pipe: the script stops this Host half way, and writing to a pipe nobody reads would then
        /// stop the script too.
        /// </summary>
        public ProcessStartInfo CreateStartInfo(string version, string logPath)
        {
            ProcessStartInfo start = new("bash") { UseShellExecute = false };
            foreach (string argument in (string[])["-c", "exec bash \"$0\" --version \"$1\" >\"$2\" 2>&1 </dev/null", Script, version, logPath])
            {
                start.ArgumentList.Add(argument);
            }

            start.Environment["MOSAICSHELL_PREFIX"] = Prefix;
            return start;
        }

        /// <summary>Why the script stopped, from what it wrote.</summary>
        public static string FailureIn(string log)
        {
            string? line = log.Split('\n').LastOrDefault(static l => l.StartsWith(ErrorMark, StringComparison.Ordinal));
            return line is null ? "the install script stopped early" : line[ErrorMark.Length..].Trim();
        }
    }
}
