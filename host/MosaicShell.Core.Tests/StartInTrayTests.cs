using FluentAssertions;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    public sealed class StartInTrayTests : IDisposable
    {
        public void Dispose()
        {
            HostLaunchOptions.ResetForTests();
        }

        [Fact]
        public void Sign_in_shows_the_Hub_until_the_user_says_otherwise()
        {
            _ = new HubSettings().StartInTray.Should().BeFalse();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_Store_startup_task_carries_no_arguments_so_the_saved_setting_decides(bool startInTray)
        {
            HostLaunchOptions.Apply([]);

            HostLaunchOptions.ApplyStartupTask(startInTray);

            _ = HostLaunchOptions.IsTrayOnly.Should().Be(startInTray);
        }

#if WINDOWS
        [WindowsTheory]
        [InlineData(true, "--tray-only")]
        [InlineData(false, "")]
        public void The_Windows_shortcut_starts_the_Host_with_the_right_arguments(bool inTray, string expected)
        {
            string root = Directory.CreateTempSubdirectory("mosaicshell-startup-").FullName;
            try
            {
                string shortcut = Path.Combine(root, "Startup", "MosaicShell.Host.lnk");
                string exe = Environment.ProcessPath!;

                Services.WindowsAutostartService.WriteShortcut(shortcut, exe, inTray);

                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
                dynamic link = shell.CreateShortcut(shortcut);
                _ = ((string)link.TargetPath).Should().BeEquivalentTo(exe);
                _ = ((string)link.Arguments).Should().Be(expected);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
#endif
    }
}
