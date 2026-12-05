using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Ipc;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public class CapabilityStoreMosaicTests
    {
        [Fact]
        public void SaveArmed_persists_multiple_modules()
        {
            string root = Path.Combine(Path.GetTempPath(), "MosaicCapStore_" + Guid.NewGuid().ToString("N"));
            AppPaths.SetRootOverride(root);
            AppPaths.EnsureLayout();
            try
            {
                CapabilityStore.SaveArmed(["Tessera", "Mixdeck", "Slate"]);
                List<string> loaded = CapabilityStore.Load().Armed;
                _ = loaded.Should().BeEquivalentTo(["Tessera", "Mixdeck", "Slate"]);
            }
            finally
            {
                AppPaths.ClearRootOverride();
                try { Directory.Delete(root, true); } catch { /* ignore */ }
            }
        }
    }

    public class HostLaunchOptionsTests
    {
        [Fact]
        public void Default_is_full_hub()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply([]);
            _ = HostLaunchOptions.IsTrayOnly.Should().BeFalse();
        }

        [Fact]
        public void Tray_only_flag_sets_mode()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply(["--tray-only"]);
            _ = HostLaunchOptions.IsTrayOnly.Should().BeTrue();
            _ = HostLaunchOptions.TesseraNativeTranslucencyTrial.Should().BeFalse();
        }

        [Fact]
        public void Tessera_native_translucency_flag_is_opt_in()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply([HostLaunchOptions.TesseraNativeTranslucencyTrialFlag]);
            _ = HostLaunchOptions.TesseraNativeTranslucencyTrial.Should().BeTrue();
            _ = HostLaunchOptions.IsTrayOnly.Should().BeFalse();
        }

        [Fact]
        public void The_flag_name_from_before_the_native_translucency_rename_still_works()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply(["--tessera-os-acrylic"]);
            _ = HostLaunchOptions.TesseraNativeTranslucencyTrial.Should().BeTrue();
        }

        [Fact]
        public void Tessera_force_software_render_flag_is_opt_in()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply([HostLaunchOptions.TesseraForceSoftwareRenderFlag]);
            _ = HostLaunchOptions.TesseraForceSoftwareRender.Should().BeTrue();
            _ = HostLaunchOptions.TesseraNativeTranslucencyTrial.Should().BeFalse();
        }

        [Fact]
        public void Apply_resets_acrylic_trial_so_alpha_rollback_is_omit_the_flag()
        {
            HostLaunchOptions.ResetForTests();
            HostLaunchOptions.Apply([HostLaunchOptions.TesseraNativeTranslucencyTrialFlag]);
            HostLaunchOptions.Apply(["--tray-only"]);
            _ = HostLaunchOptions.TesseraNativeTranslucencyTrial.Should().BeFalse();
            _ = HostLaunchOptions.IsTrayOnly.Should().BeTrue();
        }
    }

    public class CapabilityEventBusTests
    {
        [Fact]
        public void Subscribe_receives_published_kind()
        {
            CapabilityEventBus bus = new();
            CapabilityEvent? received = null;
            using IDisposable sub = bus.Subscribe(CapabilityEventKind.VolumeChanged, e => received = e);
            bus.Publish(new CapabilityEvent(CapabilityEventKind.VolumeChanged));
            _ = received.Should().NotBeNull();
            _ = received.Kind.Should().Be(CapabilityEventKind.VolumeChanged);
        }

        [Fact]
        public void SubscribeAll_receives_any_kind()
        {
            CapabilityEventBus bus = new();
            int count = 0;
            using IDisposable sub = bus.SubscribeAll(_ => count++);
            bus.Publish(new CapabilityEvent(CapabilityEventKind.MediaProgress));
            bus.Publish(new CapabilityEvent(CapabilityEventKind.CapabilityArmed, "Tessera"));
            _ = count.Should().Be(2);
        }
    }

    public class CapabilityIpcCodecTests
    {
        [Fact]
        public void Flyout_request_round_trips_through_dto()
        {
            FlyoutRequest request = new(
                "Tessera",
                "media",
                StyleId: "Fluent",
                Payload: new Dictionary<string, string> { ["title"] = "Track" });

            FlyoutRequest back = CapabilityIpcCodec.FromDto(CapabilityIpcCodec.ToDto(request));
            _ = back.ModuleId.Should().Be("Tessera");
            _ = back.Kind.Should().Be("media");
            _ = back.StyleId.Should().Be("Fluent");
            _ = back.Payload!["title"].Should().Be("Track");
        }
    }

    public class CapabilityDaemonEventBusTests : IDisposable
    {
        private readonly string _root;

        public CapabilityDaemonEventBusTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "MosaicBus_" + Guid.NewGuid().ToString("N"));
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, "Tessera"));
            ModuleManifest.WriteDefault("Tessera");
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Fact]
        public async Task Arm_publishes_capability_armed()
        {
            CapabilityEventBus bus = new();
            string? armedId = null;
            using IDisposable sub = bus.Subscribe(CapabilityEventKind.CapabilityArmed, e => armedId = e.SourceModuleId);

            CapabilityRegistry registry = new();
            registry.Register(new FakeDaemonCapabilityFactory("Tessera"));
            FakeDaemonUiBridge ui = new();
            using CapabilityDaemon daemon = new(registry, HostServicesFakes.Create(), ui, bus);
            _ = await daemon.ArmAsync("Tessera");

            _ = armedId.Should().Be("Tessera");
        }

        private sealed class FakeDaemonCapabilityFactory(string moduleId) : ICapabilityFactory
        {
            public string ModuleId => moduleId;
            public IModuleCapability Create(ModuleManifest manifest, ICapabilityContext context)
            {
                return new FakeDaemonCapability(moduleId);
            }
        }

        private sealed class FakeDaemonCapability(string moduleId) : IModuleCapability
        {
            public string ModuleId => moduleId;
            public bool IsArmed { get; private set; }
            public Task ArmAsync(CancellationToken cancellationToken = default)
            {
                IsArmed = true;
                return Task.CompletedTask;
            }

            public Task DisarmAsync(CancellationToken cancellationToken = default)
            {
                IsArmed = false;
                return Task.CompletedTask;
            }

            public void Dispose() { }
        }

        private sealed class FakeDaemonUiBridge : ICapabilityUiBridge
        {
            public IFlyoutPresenter Flyouts { get; } = new NullFlyoutPresenter();
            public IHostUiBridge HostUi { get; } = NullHostUiBridge.Instance;
            public void RunOnHostThread(Action action)
            {
                action();
            }
        }
    }
}
