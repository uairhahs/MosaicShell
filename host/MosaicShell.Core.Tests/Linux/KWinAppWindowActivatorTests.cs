using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Kde;
using MosaicShell.Core.Services.Linux;

namespace MosaicShell.Core.Tests.Linux
{
    public sealed class KWinAppWindowActivatorTests
    {
        private static readonly AppWindowTarget Target = new(57814, "vivaldi-stable", "On You");

        [LinuxBusFact]
        public async Task It_says_that_there_was_a_window()
        {
            await Run(KWinActivatePolicy.Found, found: true);
        }

        [LinuxBusFact]
        public async Task It_says_that_there_was_none()
        {
            await Run("none", found: false);
        }

        [LinuxBusFact]
        public async Task A_kwin_that_says_nothing_had_no_window()
        {
            await Run(report: null, found: false);
        }

        private static async Task Run(string? report, bool found)
        {
            using PrivateDBus dbus = PrivateDBus.Start();
            using FakeKWinReporter kwin = await FakeKWinReporter.StartAsync(dbus.Address, report);
            using KWinAppWindowActivator activator = new(dbus.Address);

            _ = (await activator.ActivateAsync(Target)).Should().Be(found);

            string load = "loadScript " + KWinActivatePolicy.ScriptName;
            string unload = "unloadScript " + KWinActivatePolicy.ScriptName;
            _ = kwin.Calls().Should().Equal(unload, load, "start", unload);
            _ = kwin.LoadedScript.Should().StartWith(KWinActivatePolicy.Script(Target, "*")[..200]);
        }

        [LinuxBusFact]
        public async Task Without_kwin_or_a_bus_nothing_happens_and_nothing_throws()
        {
            using PrivateDBus dbus = PrivateDBus.Start();
            using KWinAppWindowActivator noKWin = new(dbus.Address);
            using KWinAppWindowActivator noBus = new(address: "");

            _ = (await noKWin.ActivateAsync(Target)).Should().BeFalse();
            _ = (await noBus.ActivateAsync(Target)).Should().BeFalse();
        }
    }
}
