namespace MosaicShell.Core.Modules
{
    /// <summary>Searchable launch targets for Inlay pins / Chord actions.</summary>
    public sealed record LaunchTarget(string DisplayName, string Target, string Group)
    {
        /// <summary>More words it is found by.</summary>
        public string Words { get; init; } = "";
    }

    public static class LaunchTargetCatalog
    {
        private const string SettingsGroup = "Settings";
        private const string ShellGroup = "Shell";

        private static IReadOnlyList<LaunchTarget>? _cached;

        public static IReadOnlyList<LaunchTarget> All()
        {
            if (_cached is not null)
            {
                return _cached;
            }

            _cached = Build(OperatingSystem.IsWindows(), Installed());
            return _cached;
        }

        /// <summary>Looks for apps again, so one installed since then is found. It reads many files: not for the UI thread.</summary>
        public static IReadOnlyList<LaunchTarget> Renew()
        {
            _cached = null;
            return All();
        }

        /// <summary>The apps by name, then the settings pages. An app that is there twice is listed once.</summary>
        internal static IReadOnlyList<LaunchTarget> Build(bool windows, IEnumerable<LaunchTarget> installed)
        {
            return [.. (windows ? BuiltIns : []).Concat(installed)
                .DistinctBy(t => t.Target, StringComparer.OrdinalIgnoreCase)
                .DistinctBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t.Group is SettingsGroup or ShellGroup)
                .ThenBy(t => t.DisplayName, StringComparer.CurrentCultureIgnoreCase)];
        }

        /// <summary>A page of the system's settings, not an app.</summary>
        public static bool IsSettings(LaunchTarget target)
        {
            return target.Group == SettingsGroup;
        }

        /// <summary>One of the entries that every Windows has, and nothing else does.</summary>
        internal static bool IsWindowsOnly(string target)
        {
            return BuiltIns.Any(t => t.Target.Equals(target, StringComparison.OrdinalIgnoreCase));
        }

        public static bool TryResolveLabel(string? labelOrTarget, out string target, out string displayName)
        {
            return TryResolveLabel(labelOrTarget, All(), out target, out displayName);
        }

        internal static bool TryResolveLabel(
            string? labelOrTarget, IReadOnlyList<LaunchTarget> catalog, out string target, out string displayName)
        {
            target = "";
            displayName = "";
            if (string.IsNullOrWhiteSpace(labelOrTarget))
            {
                return false;
            }

            string text = labelOrTarget.Trim();

            foreach (LaunchTarget t in catalog)
            {
                string label = $"{t.DisplayName}  ({t.Target})";
                if (label.Equals(text, StringComparison.OrdinalIgnoreCase) ||
                    t.Target.Equals(text, StringComparison.OrdinalIgnoreCase) ||
                    t.DisplayName.Equals(text, StringComparison.OrdinalIgnoreCase))
                {
                    target = t.Target;
                    displayName = t.DisplayName;
                    return true;
                }
            }

            // Allow free-form paths / URIs the user typed.
            target = text;
            displayName = Path.GetFileNameWithoutExtension(text);
            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = text;
            }

            return true;
        }

        public static IEnumerable<string> DisplayLabels()
        {
            return All().Select(t => $"{t.DisplayName}  ({t.Target})");
        }

        private static readonly LaunchTarget[] BuiltIns =
        [
            new("Notepad", "notepad", "Apps"),
            new("Calculator", "calc", "Apps"),
            new("File Explorer", "explorer", "Apps"),
            new("Command Prompt", "cmd", "Apps"),
            new("Windows Terminal", "wt", "Apps"),
            new("PowerShell", "powershell", "Apps"),
            new("Paint", "mspaint", "Apps"),
            new("Snipping Tool", "snippingtool", "Apps"),
            new("Task Manager", "taskmgr", "Apps"),
            new("Control Panel", "control", "Apps"),
            new("Run dialog", "shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}", ShellGroup),
            new("Settings", "ms-settings:", SettingsGroup),
            new("Settings - System", "ms-settings:system", SettingsGroup),
            new("Settings - Display", "ms-settings:display", SettingsGroup),
            new("Settings - Sound", "ms-settings:sound", SettingsGroup),
            new("Settings - Bluetooth", "ms-settings:bluetooth", SettingsGroup),
            new("Settings - Network", "ms-settings:network", SettingsGroup),
            new("Settings - Personalization", "ms-settings:personalization", SettingsGroup),
            new("Settings - Apps", "ms-settings:appsfeatures", SettingsGroup),
            new("Settings - Privacy", "ms-settings:privacy", SettingsGroup),
            new("Settings - Update", "ms-settings:windowsupdate", SettingsGroup),
        ];

#if !WINDOWS
        private static IEnumerable<LaunchTarget> Installed()
        {
            return OperatingSystem.IsLinux()
                ? Services.Linux.LinuxAppLauncher.Apps().Select(app => new LaunchTarget(app.Entry.Name, app.Id, "Apps") { Words = app.Entry.Words })
                    .Concat(Services.Linux.LinuxAppLauncher.SettingsPages().Select(page =>
                        new LaunchTarget("Settings - " + page.Entry.Name, page.Id, SettingsGroup) { Words = page.Entry.Words }))
                : [];
        }
#else
        private static IEnumerable<LaunchTarget> Installed()
        {
            string[] roots =
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs")
            ];

            // A folder this user may not read is skipped, not the end of the list.
            EnumerationOptions all = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };
            return roots.Where(Directory.Exists)
                .SelectMany(root => Directory.EnumerateFiles(root, "*.lnk", all))
                .Select(file => new LaunchTarget(Path.GetFileNameWithoutExtension(file), file, "Start Menu"))
                .Where(t => !string.IsNullOrWhiteSpace(t.DisplayName)
                    && !t.DisplayName.StartsWith("uninstall", StringComparison.OrdinalIgnoreCase));
        }
#endif
    }
}
