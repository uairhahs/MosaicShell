using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.ViewModels;

namespace MosaicShell.Host.Tests
{
    /// <summary>The Settings switch that keeps the Hub window closed at sign-in.</summary>
    public sealed class StartInTraySettingTests : HeadlessHostTest
    {
        private sealed class NullSurfaces : ITileSurfaceHost
        {
            public bool Show(string moduleId, out string? error)
            {
                error = null;
                return true;
            }

            public void Focus(string moduleId)
            {
            }

            public void Close(string moduleId)
            {
            }
        }

        private static MainViewModel Hub(out FakeAutostartService autostart)
        {
            HostServices services = HostServicesFakes.Create();
            autostart = (FakeAutostartService)services.Autostart;
            return new MainViewModel(new TileRuntime(new NullSurfaces()), services, null);
        }

        [AvaloniaFact]
        public void Turning_it_on_is_saved_and_rewrites_the_sign_in_start()
        {
            MainViewModel vm = Hub(out FakeAutostartService autostart);
            vm.ToggleAutostartCommand.Execute(null);
            _ = autostart.InTray.Should().BeFalse();

            vm.StartInTray = true;

            _ = autostart.IsEnabled.Should().BeTrue();
            _ = autostart.InTray.Should().BeTrue();
            _ = ModuleSettingsStore.Load("Hub", () => new HubSettings()).StartInTray.Should().BeTrue();
        }

        [AvaloniaFact]
        public void It_never_turns_the_sign_in_start_on_by_itself_but_is_used_when_that_is_turned_on()
        {
            MainViewModel vm = Hub(out FakeAutostartService autostart);

            vm.StartInTray = true;
            _ = autostart.IsEnabled.Should().BeFalse();

            vm.ToggleAutostartCommand.Execute(null);
            _ = autostart.InTray.Should().BeTrue();
        }
    }
}
