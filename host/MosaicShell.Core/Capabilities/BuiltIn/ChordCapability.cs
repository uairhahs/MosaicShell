using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Capabilities.BuiltIn
{
    /// <summary>Opens Chord with its shortcut, and an action of its own shortcut without Chord, with a short notice.</summary>
    public sealed class ChordCapability : HotkeyOverlayCapability
    {
        private readonly OptionalHotkeys _shortcuts;
        private readonly IHostUiBridge _hostUi;
        private readonly IRunningApps _running;
        private readonly Func<string, bool> _launch;

        public ChordCapability(ICapabilityContext context) : this(context, AppLauncher.TryLaunch)
        {
        }

        internal ChordCapability(ICapabilityContext context, Func<string, bool> launch)
            : base(ModuleIds.Chord, context, () => Load().HotkeyGesture, Persist)
        {
            _shortcuts = new OptionalHotkeys(context.Services, ModuleIds.Chord);
            _hostUi = context.Ui.HostUi;
            _running = context.Services.RunningApps;
            _launch = launch;
        }

        protected override string? ArmMore()
        {
            ChordSettings settings = Load();
            foreach ((int index, ChordAction action) in settings.Actions.Index())
            {
                _shortcuts.Add($"cap:Chord:open:{index}:{action.Name}", action.Shortcut, () => Open(action));
            }

            return _shortcuts.Error;
        }

        protected override void DisarmMore()
        {
            _shortcuts.Clear();
        }

        private void Open(ChordAction action)
        {
            bool opened = _running.ShowOrLaunch(action.Target, _launch);
            // Read now: a changed notice does not arm Chord again.
            string place = Load().Notice;
            if (place != ChordNotices.None || !opened)
            {
                _hostUi.ShowLaunchNotice(new LaunchNotice(action.Name, action.Target, place, opened));
            }
        }

        private static ChordSettings Load()
        {
            return ModuleSettingsStore.Load(ModuleIds.Chord, () => new ChordSettings());
        }

        private static void Persist(string gesture)
        {
            ChordSettings settings = Load();
            settings.HotkeyGesture = gesture;
            ModuleSettingsStore.Save(ModuleIds.Chord, settings);
        }
    }
}
