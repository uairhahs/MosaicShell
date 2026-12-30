using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Capabilities.BuiltIn
{
    /// <summary>Armed hotkey opens and closes its Host overlay via <see cref="IHostUiBridge"/>.</summary>
    public class HotkeyOverlayCapability(
        string moduleId,
        ICapabilityContext context,
        Func<string> loadGesture,
        Action<string>? persistGesture = null) : IModuleCapability
    {
        private readonly HostServices _services = context.Services;
        private readonly IHostUiBridge _hostUi = context.Ui.HostUi;
        private readonly string _hotkeyId = "cap:" + moduleId;

        public string ModuleId { get; } = moduleId;
        public bool IsArmed { get; private set; }
        public string? HotkeyError { get; private set; }

        /// <summary>Starts what a module has besides its overlay. Returns what went wrong, or null.</summary>
        protected virtual string? ArmMore()
        {
            return null;
        }

        protected virtual void DisarmMore()
        {
        }

        public Task ArmAsync(CancellationToken cancellationToken = default)
        {
            if (IsArmed)
            {
                return Task.CompletedTask;
            }

            HotkeyError = RegisterOverlay();
            string? more = ArmMore();
            HotkeyError ??= more;
            IsArmed = true;
            return Task.CompletedTask;
        }

        /// <summary>Registers the shortcut that opens the overlay. Returns what went wrong, or null.</summary>
        private string? RegisterOverlay()
        {
            string raw = loadGesture() ?? "";
            string gesture = HotkeyGestureParser.EnsureRegisterable(ModuleId, raw);
            if (!string.Equals(raw.Trim(), gesture, StringComparison.OrdinalIgnoreCase))
            {
                persistGesture?.Invoke(gesture);
            }

            if (_services.Features.MissingText(HostPlatform.DesktopFeature.GlobalHotkeys) is string noRoute)
            {
                DiagnosticLog.Append("hotkeys.log", $"{ModuleId} {gesture} not registered: {noRoute}");
                return noRoute;
            }

            if (!HotkeyGestureParser.TryParse(gesture, out ModifierKeys mods, out int vk))
            {
                return $"Could not parse hotkey '{raw}'.";
            }

            if (!_services.Hotkeys.Register(_hotkeyId, mods, vk, OnHotkey))
            {
                string taken = HotkeyGestureParser.TakenError(gesture, OperatingSystem.IsWindows());
                DiagnosticLog.Append("hotkeys.log", $"{ModuleId} {gesture} not registered: {taken}");
                return taken;
            }

            DiagnosticLog.Append("hotkeys.log", $"{ModuleId} {gesture} registered");
            return null;
        }

        public Task DisarmAsync(CancellationToken cancellationToken = default)
        {
            if (!IsArmed)
            {
                return Task.CompletedTask;
            }

            _services.Hotkeys.Unregister(_hotkeyId);
            DisarmMore();
            HotkeyError = null;
            IsArmed = false;
            return Task.CompletedTask;
        }

        /// <summary>Whether to leave the shortcut alone while a window fills the screen.</summary>
        protected virtual bool SkipsFullScreen => false;

        private void OnHotkey()
        {
            DiagnosticLog.Append("hotkeys.log", $"{ModuleId} pressed");
            if (SkipsFullScreen && _services.Fullscreen.IsForegroundFullscreen && !_hostUi.IsOverlayOpen(ModuleId))
            {
                return;
            }

            _ = _hostUi.ToggleOverlayAsync(ModuleId).ContinueWith(
                t => DiagnosticLog.Append("hotkeys.log", $"{ModuleId} toggle failed: {t.Exception?.GetBaseException().Message}"),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }

        public void Dispose()
        {
            DisarmAsync().GetAwaiter().GetResult();
        }
    }

    public sealed class MixdeckCapability(ICapabilityContext context) : HotkeyOverlayCapability("Mixdeck", context,
            () => ModuleSettingsStore.Load("Mixdeck", () => new MixdeckSettings()).HotkeyGesture,
            PersistMixdeck)
    {
        private static void PersistMixdeck(string g)
        {
            MixdeckSettings s = ModuleSettingsStore.Load("Mixdeck", () => new MixdeckSettings());
            s.HotkeyGesture = g;
            ModuleSettingsStore.Save("Mixdeck", s);
        }
    }

    public sealed class InlayCapability(ICapabilityContext context) : HotkeyOverlayCapability("Inlay", context,
            () => ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).HotkeyGesture,
            PersistInlay)
    {
        private readonly IHostUiBridge _hostUi = context.Ui.HostUi;

        protected override bool SkipsFullScreen => ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).SkipFullScreen;

        /// <summary>People type as soon as they have pressed the shortcut, and what is typed too early goes to another window.</summary>
        protected override string? ArmMore()
        {
            _hostUi.KeepOverlayReady(ModuleId, ready: true);
            return null;
        }

        protected override void DisarmMore()
        {
            _hostUi.KeepOverlayReady(ModuleId, ready: false);
        }

        private static void PersistInlay(string g)
        {
            InlaySettings s = ModuleSettingsStore.Load("Inlay", () => new InlaySettings());
            s.HotkeyGesture = g;
            ModuleSettingsStore.Save("Inlay", s);
        }
    }

    public sealed class SubstrateCapability(ICapabilityContext context) : HotkeyOverlayCapability("Substrate", context,
            () => ModuleSettingsStore.Load("Substrate", () => new SubstrateSettings()).HotkeyGesture,
            PersistSubstrate)
    {
        private static void PersistSubstrate(string g)
        {
            SubstrateSettings s = ModuleSettingsStore.Load("Substrate", () => new SubstrateSettings());
            s.HotkeyGesture = g;
            ModuleSettingsStore.Save("Substrate", s);
        }
    }

    public sealed class SlateCapability(ICapabilityContext context) : IModuleCapability
    {
        private readonly HostServices _services = context.Services;
        private readonly IHostUiBridge _hostUi = context.Ui.HostUi;
        private readonly OptionalHotkeys _shortcuts = new(context.Services, "Slate");

        private const string ShowId = "cap:Slate:show";
        private const string PauseId = "cap:Slate:pause";
        private static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(3);

        private Timer? _retry;

        public string ModuleId => "Slate";
        public bool IsArmed { get; private set; }

        /// <summary>Why one of its optional shortcuts does not work, or null.</summary>
        public string? HotkeyError => _shortcuts.Error;

        public Task ArmAsync(CancellationToken cancellationToken = default)
        {
            if (IsArmed)
            {
                return Task.CompletedTask;
            }

            SlateSettings settings = LoadSettings();
            _shortcuts.Add(ShowId, settings.ShowNowGesture, Show);
            _shortcuts.Add(PauseId, settings.PauseGesture, TogglePaused);
            _services.Idle.Threshold = TimeSpan.FromSeconds(Math.Max(30, settings.IdleSeconds));
            _services.Idle.IdleThresholdReached += OnIdle;
            _services.Idle.Start();
            IsArmed = true;
            return Task.CompletedTask;
        }

        public Task DisarmAsync(CancellationToken cancellationToken = default)
        {
            if (!IsArmed)
            {
                return Task.CompletedTask;
            }

            _shortcuts.Clear();
            _services.Idle.IdleThresholdReached -= OnIdle;
            _retry?.Dispose();
            _retry = null;
            _services.Idle.Stop();
            _hostUi.CloseOverlay(ModuleId);
            IsArmed = false;
            return Task.CompletedTask;
        }

        private void OnIdle(object? s, EventArgs e)
        {
            _retry?.Dispose();
            _retry = null;
            if (!ShowUnlessHeldBack())
            {
                // The threshold is reported once. A video that ends later must still be followed by the clock.
                _retry = new Timer(Retry, null, RetryEvery, RetryEvery);
            }
        }

        private void Retry(object? state)
        {
            if (_services.Idle.IdleTime < _services.Idle.Threshold || ShowUnlessHeldBack())
            {
                _retry?.Dispose();
                _retry = null;
            }
        }

        private bool ShowUnlessHeldBack()
        {
            SlateSettings settings = LoadSettings();
            if (settings.Paused
                || (settings.HideOnFullscreen && _services.Fullscreen.IsForegroundFullscreen)
                || (settings.NotWhileMediaPlays && _services.Media.Current is { IsPlaying: true }))
            {
                return false;
            }

            Show();
            return true;
        }

        private void Show()
        {
            _ = _hostUi.OpenOverlayAsync(ModuleId);
        }

        private static void TogglePaused()
        {
            SlateSettings settings = LoadSettings();
            settings.Paused = !settings.Paused;
            ModuleSettingsStore.Save("Slate", settings);
        }

        private static SlateSettings LoadSettings()
        {
            return ModuleSettingsStore.Load("Slate", () => new SlateSettings());
        }

        public void Dispose()
        {
            DisarmAsync().GetAwaiter().GetResult();
        }
    }

    public static class BuiltInCapabilityFactories
    {
        public static void RegisterAll(CapabilityRegistry registry)
        {
            registry.Register(new DelegateFactory("Tessera", (m, c) => new TesseraCapability(c)));
            registry.Register(new DelegateFactory("Mixdeck", (m, c) => new MixdeckCapability(c)));
            registry.Register(new DelegateFactory("Inlay", (m, c) => new InlayCapability(c)));
            registry.Register(new DelegateFactory("Chord", (m, c) => new ChordCapability(c)));
            registry.Register(new DelegateFactory("Substrate", (m, c) => new SubstrateCapability(c)));
            registry.Register(new DelegateFactory("Slate", (m, c) => new SlateCapability(c)));
        }

        private sealed class DelegateFactory(
            string moduleId,
            Func<ModuleManifest, ICapabilityContext, IModuleCapability> create) : ICapabilityFactory
        {
            public string ModuleId => moduleId;
            public IModuleCapability Create(ModuleManifest manifest, ICapabilityContext context)
            {
                return create(manifest, context);
            }
        }
    }
}
