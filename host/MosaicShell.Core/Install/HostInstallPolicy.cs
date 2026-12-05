namespace MosaicShell.Core.Install
{
    /// <summary>Default install destinations and shortcut names for Host setup.</summary>
    public static class HostInstallPolicy
    {
        public const string TrayOnlyArg = "--tray-only";

        /// <summary>Module ids the Host installs on its first run (<see cref="DefaultModulesPolicy"/>).</summary>
        public static IReadOnlyList<string> DefaultModuleIds { get; } = ["Tessera", "Mixdeck"];
    }
}
