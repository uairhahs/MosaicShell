using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FluentAssertions;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.BrowserBridge;
using MosaicShell.Host.ViewModels;

namespace MosaicShell.Host.Tests
{
    /// <summary>Settings' Browser media section while a person pairs Grout.</summary>
    public sealed class GroutPairingSettingsTests : HeadlessHostTest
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

        private sealed class FakePairing : IBrowserMediaSource, IBrowserConnectionStatus, IBrowserPairingSource, IBrowserPairing
        {
            public BrowserPairingState State { get; set; } = new(BrowserPairingStep.Closed, null, false, null, []);

            public List<string> Asked { get; } = [];

            public BrowserPlayerSnapshot? Active => null;

            public event EventHandler? Changed { add { } remove { } }

            public event EventHandler? PairingChanged;

            public int BrowserConnections => State.Browsers.Count(b => b.Connected);

            IBrowserPairing? IBrowserPairingSource.Pairing => this;

            BrowserPairingState IBrowserPairing.Pairing => State;

            public void Raise(BrowserPairingState state)
            {
                State = state;
                PairingChanged?.Invoke(this, EventArgs.Empty);
            }

            public void OpenPairing()
            {
                Asked.Add("open");
            }

            public void ConfirmPairing()
            {
                Asked.Add("confirm");
            }

            public void CancelPairing()
            {
                Asked.Add("cancel");
            }

            public void Forget(string id)
            {
                Asked.Add("forget " + id);
            }

            public Task SetLikedAsync(bool liked)
            {
                return Task.CompletedTask;
            }

            public Task SetDislikedAsync(bool disliked)
            {
                return Task.CompletedTask;
            }

            public Task ToggleShuffleAsync()
            {
                return Task.CompletedTask;
            }

            public Task ToggleRepeatAsync()
            {
                return Task.CompletedTask;
            }

            public void Dispose()
            {
            }
        }

        private static MainViewModel Settings(FakePairing pairing)
        {
            HostServices services = HostServicesFakes.Create(
                media: new CompositeMediaSessionService(new FakeMediaSessionService(), pairing));
            MainViewModel vm = new(new TileRuntime(new NullSurfaces()), services, null);
            vm.NavigateCommand.Execute("Settings");
            return vm;
        }

        [AvaloniaFact]
        public void The_code_appears_as_soon_as_the_browser_asks_and_the_buttons_reach_the_pairing()
        {
            FakePairing pairing = new();
            MainViewModel vm = Settings(pairing);
            _ = vm.Grout.Status.Should().Be("Grout is not paired.");
            _ = vm.OffersMainPairing.Should().BeTrue();
            vm.PairGroutCommand.Execute(null);

            pairing.Raise(new BrowserPairingState(BrowserPairingStep.Compare, "482913", false, null, []));
            Dispatcher.UIThread.RunJobs();

            _ = vm.Grout.Code.Should().Be("482 913");
            _ = vm.IsGroutWaiting.Should().BeTrue();
            vm.ConfirmGroutPairingCommand.Execute(null);
            vm.CancelGroutPairingCommand.Execute(null);
            _ = pairing.Asked.Should().Equal("open", "confirm", "cancel");
        }

        [AvaloniaFact]
        public void Paired_browsers_are_listed_and_can_be_forgotten()
        {
            FakePairing pairing = new();
            MainViewModel vm = Settings(pairing);

            pairing.Raise(new BrowserPairingState(BrowserPairingStep.Closed, null, false, null,
                [new PairedBrowserInfo("abc", "Microsoft Edge", new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero), true)]));
            Dispatcher.UIThread.RunJobs();

            _ = vm.IsGroutConnected.Should().BeTrue();
            _ = vm.OffersOtherPairing.Should().BeTrue();
            _ = vm.PairedBrowsers.Single().PairedText.Should().Be("Paired 29 December 2026");
            vm.ForgetBrowserCommand.Execute("abc");
            _ = pairing.Asked.Should().Equal("forget abc");
        }
    }
}
