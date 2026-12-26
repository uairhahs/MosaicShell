using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Update;
using MosaicShell.Host.ViewModels;
using MosaicShell.Host.Views;

namespace MosaicShell.Host.Tests
{
    /// <summary>The question before an update, and what the Hub says when the Linux install script gives up.</summary>
    public sealed class LinuxUpdateTests : HeadlessHostTest
    {
        [AvaloniaTheory]
        [InlineData("Update now", true)]
        [InlineData("Later", false)]
        public async Task The_question_returns_the_button_pressed(string button, bool expected)
        {
            Window owner = new();
            owner.Show();
            UpdatePrompt prompt = new("2099.1.2-b3", "What happens");
            Task<bool> answer = prompt.ShowDialog<bool>(owner);

            prompt.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, button))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            _ = (await answer).Should().Be(expected);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task A_failed_update_says_why()
        {
            if (!OperatingSystem.IsLinux())
            {
                return;
            }

            string script = Path.GetTempFileName();
            await File.WriteAllTextAsync(script, "echo 'error: checksum mismatch, not installing (try again)' >&2; exit 1");
            MainViewModel vm = new(new TileRuntime(new NullSurfaces()), HostServicesFakes.Create(), null);

            await vm.UpdateLinuxInstallAsync(new LinuxInstall(script, "/nowhere"), "2099.1.2-b3");

            _ = vm.UpdateStatus.Should().Be("Update failed: checksum mismatch, not installing (try again)");
            File.Delete(script);
        }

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
    }
}
