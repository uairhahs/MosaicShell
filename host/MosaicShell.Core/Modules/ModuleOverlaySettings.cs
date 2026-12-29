using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules
{
    /// <summary>Overlay chrome settings shared by capability overlays.</summary>
    public static class ModuleOverlaySettings
    {
        public static bool CloseOnEscape(string moduleId)
        {
            return moduleId switch
            {
                "Mixdeck" => Runtime.ModuleSettingsStore.Load("Mixdeck", () => new MixdeckSettings()).CloseOnEscape,
                "Inlay" => Runtime.ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).CloseOnEscape,
                "Chord" => Runtime.ModuleSettingsStore.Load("Chord", () => new ChordSettings()).CloseOnEscape,
                "Substrate" => Runtime.ModuleSettingsStore.Load("Substrate", () => new SubstrateSettings()).CloseOnEscape,
                _ => true
            };
        }

        /// <summary>What an overlay's dismiss button says. Esc only reaches an overlay that has the focus.</summary>
        public static string DismissPrompt(string moduleId, bool hasFocus)
        {
            return hasFocus && CloseOnEscape(moduleId) ? "Esc or click to dismiss" : "Click to dismiss";
        }
    }
}
