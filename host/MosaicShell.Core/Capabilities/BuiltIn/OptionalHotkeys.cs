using MosaicShell.Core.Services;

namespace MosaicShell.Core.Capabilities.BuiltIn
{
    /// <summary>The shortcuts a module can do without, released together.</summary>
    public sealed class OptionalHotkeys(HostServices services, string moduleId)
    {
        private readonly List<string> _ids = [];

        /// <summary>Why the first one that failed does not work, or null.</summary>
        public string? Error { get; private set; }

        /// <summary>Registers <paramref name="gesture"/>; an empty one is no problem.</summary>
        public void Add(string id, string gesture, Action pressed)
        {
            if (!HotkeyGestureParser.TryParse(gesture, out ModifierKeys mods, out int vk))
            {
                return;
            }

            string? error = services.Features.MissingText(HostPlatform.DesktopFeature.GlobalHotkeys);
            if (error is null)
            {
                if (services.Hotkeys.Register(id, mods, vk, pressed))
                {
                    _ids.Add(id);
                    return;
                }

                error = HotkeyGestureParser.TakenError(gesture, OperatingSystem.IsWindows());
            }

            DiagnosticLog.Append("hotkeys.log", $"{moduleId} {gesture} not registered: {error}");
            Error ??= error;
        }

        public void Clear()
        {
            _ids.ForEach(services.Hotkeys.Unregister);
            _ids.Clear();
            Error = null;
        }
    }
}
