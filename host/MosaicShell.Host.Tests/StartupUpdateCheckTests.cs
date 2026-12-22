using System.Net;
using System.Text;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.ViewModels;

namespace MosaicShell.Host.Tests
{
    /// <summary>The start's own update check: a banner for a newer release, silence for anything else.</summary>
    public sealed class StartupUpdateCheckTests : HeadlessHostTest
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

        private sealed class GitHub(HttpStatusCode status, string json) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
            }
        }

        private static MainViewModel Hub()
        {
            return new MainViewModel(new TileRuntime(new NullSurfaces()), HostServicesFakes.Create(), null);
        }

        [AvaloniaFact]
        public async Task A_newer_release_shows_the_banner()
        {
            MainViewModel vm = Hub();
            using HttpClient http = new(new GitHub(HttpStatusCode.OK, """{"tag_name":"2099.1.2-b3"}"""));

            await vm.AnnounceUpdateAsync(http);

            _ = vm.UpdateBanner.Should().Contain("2099.1.2-b3");
            _ = vm.IsBusy.Should().BeFalse();
        }

        [AvaloniaFact]
        public async Task A_failed_check_says_nothing()
        {
            MainViewModel vm = Hub();
            string before = vm.UpdateStatus;
            using HttpClient http = new(new GitHub(HttpStatusCode.ServiceUnavailable, ""));

            await vm.AnnounceUpdateAsync(http);

            _ = vm.HasUpdateBanner.Should().BeFalse();
            _ = vm.UpdateStatus.Should().Be(before);
        }

        [AvaloniaFact]
        public void The_switch_is_on_until_turned_off_and_is_saved()
        {
            MainViewModel vm = Hub();
            _ = vm.CheckForUpdatesAtStart.Should().BeTrue();

            vm.CheckForUpdatesAtStart = false;

            _ = ModuleSettingsStore.Load("Hub", () => new HubSettings()).CheckForUpdatesAtStart.Should().BeFalse();
        }
    }
}
