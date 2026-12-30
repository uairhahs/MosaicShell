using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Host.ViewModels;

namespace MosaicShell.Host.Tests
{
    /// <summary>What Add and Remove leave on screen, and the row button's name.</summary>
    public sealed class HubStepFiveFollowUpTests : HeadlessHostTest
    {
        [AvaloniaTheory]
        [InlineData("Widgets")]
        [InlineData("Home")]
        public async Task Removing_a_module_goes_back_to_where_its_page_was_opened(string from)
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, ModuleIds.Chrono));
            TileRuntime runtime = new(new ShowsEverything());
            _ = runtime.Start(ModuleIds.Chrono);
            MainViewModel vm = new(runtime, HostServicesFakes.Create(), null);
            vm.NavigateCommand.Execute(from);
            LibraryItemViewModel chrono = vm.Widgets.Single(w => w.Id == ModuleIds.Chrono);
            vm.OpenModuleCommand.Execute(chrono);
            _ = vm.ModulePage!.IsOn.Should().BeTrue("Chrono is on the desktop");

            vm.RemoveModuleCommand.Execute(chrono);
            await Task.Yield();

            _ = vm.ModulePage.Should().BeNull();
            _ = vm.SelectedPage.Should().Be(from);
            _ = vm.ToastHasUndo.Should().BeTrue();
        }

        [AvaloniaFact]
        public async Task Adding_a_module_turns_it_on_and_opens_its_page()
        {
            TileRuntime runtime = new(new ShowsEverything());
            MainViewModel vm = new(runtime, HostServicesFakes.Create(), null);
            vm.NavigateCommand.Execute("Widgets");

            await vm.AddModuleCommand.ExecuteAsync(vm.Widgets.Single(w => w.Id == ModuleIds.Chrono));

            _ = runtime.IsRunning(ModuleIds.Chrono).Should().BeTrue();
            _ = vm.ConfigModuleId.Should().Be(ModuleIds.Chrono);
            _ = vm.ModulePage!.IsOn.Should().BeTrue();
        }

        [AvaloniaFact]
        public void Each_row_button_is_named_with_its_module()
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, ModuleIds.Chrono));
            MainViewModel vm = new();
            vm.NavigateCommand.Execute("Widgets");

            LibraryItemViewModel chrono = vm.Widgets.Single(w => w.Id == ModuleIds.Chrono);
            LibraryItemViewModel pulse = vm.Widgets.Single(w => w.Id == ModuleIds.Pulse);

            _ = chrono.RowActionAutomationName.Should().Be($"{chrono.RowActionLabel} Chrono");
            _ = pulse.RowActionAutomationName.Should().Be("Add Pulse", "a screen reader heard \"Add\" on every row");
        }

        /// <summary>A surface host where every widget opens, so the runtime holds a real session.</summary>
        private sealed class ShowsEverything : ITileSurfaceHost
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
    }
}
