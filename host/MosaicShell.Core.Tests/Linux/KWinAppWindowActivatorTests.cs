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
        public async Task It_loads_the_script_runs_it_and_unloads_it()
        {
            using PrivateDBus dbus = PrivateDBus.Start();
            using FakeKWinReporter kwin = await FakeKWinReporter.StartAsync(dbus.Address, report: null);
            using KWinAppWindowActivator activator = new(dbus.Address);

            await activator.ActivateAsync(Target);

            string load = "loadScript " + KWinActivatePolicy.ScriptName;
            string unload = "unloadScript " + KWinActivatePolicy.ScriptName;
            _ = kwin.Calls().Should().Equal(unload, load, "start", unload);
            _ = kwin.LoadedScript.Should().Be(KWinActivatePolicy.Script(Target));
        }

        [LinuxBusFact]
        public async Task Without_kwin_or_a_bus_nothing_happens_and_nothing_throws()
        {
            using PrivateDBus dbus = PrivateDBus.Start();
            using KWinAppWindowActivator noKWin = new(dbus.Address);
            using KWinAppWindowActivator noBus = new(address: "");

            await noKWin.ActivateAsync(Target);
            await noBus.ActivateAsync(Target);
        }
    }
}
