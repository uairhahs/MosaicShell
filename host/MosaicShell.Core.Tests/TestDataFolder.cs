using System.Runtime.CompilerServices;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// Points a whole test run at a throwaway data folder before any test starts. Loading settings writes a file when there is
    /// none, so even a test that only reads would otherwise touch the settings of the MosaicShell installed on this computer.
    /// Both test projects compile this file.
    /// </summary>
    internal static class TestDataFolder
    {
        private const string Variable = "MOSAICSHELL_HOME";

        [ModuleInitializer]
        internal static void Use()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)))
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "MosaicTestRun_" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(Variable, root);
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                try { Directory.Delete(root, recursive: true); } catch { /* best effort */ }
            };
        }
    }
}
