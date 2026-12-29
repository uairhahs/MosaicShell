using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.BuiltIn;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>Tessera keeps quiet about what an open Substrate already shows.</summary>
    public sealed class TesseraBesideSubstrateTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicBesideSubstrate_" + Guid.NewGuid().ToString("N"));

        public TesseraBesideSubstrateTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Fact]
        public async Task No_flyout_for_the_volume_or_a_track_while_Substrate_is_open()
        {
            HostServices services = HostServicesFakes.Create();
            FakeMediaSessionService media = (FakeMediaSessionService)services.Media;
            List<FlyoutRequest> shown = [];
            RecordingHostUiBridge host = new() { OpenOverlay = ModuleIds.Substrate };
            TesseraCapability tessera = new(TestCapabilityContext.Create(services, new BridgeUi(new CaptureFlyouts(shown), host)));
            await tessera.ArmAsync();

            services.Audio.MasterVolume = 0.3;
            media.Current = new("Song", "Artist", "app", true, null, 0, 200);
            _ = shown.Should().BeEmpty();

            host.OpenOverlay = null;
            services.Audio.MasterVolume = 0.4;
            _ = shown.Should().ContainSingle().Which.Kind.Should().Be(FlyoutKinds.Volume);
            await tessera.DisarmAsync();
        }
    }
}
