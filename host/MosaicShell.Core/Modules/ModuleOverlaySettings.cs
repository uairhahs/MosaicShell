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
                "Mixdeck" => Mixdeck().CloseOnEscape,
                "Inlay" => Runtime.ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).CloseOnEscape,
                "Chord" => Runtime.ModuleSettingsStore.Load("Chord", () => new ChordSettings()).CloseOnEscape,
                "Substrate" => Runtime.ModuleSettingsStore.Load("Substrate", () => new SubstrateSettings()).CloseOnEscape,
                _ => true
            };
        }

        /// <summary>Whether it can stay open while other windows are used.</summary>
        public static bool CanPin(string moduleId)
        {
            return moduleId == ModuleIds.Mixdeck;
        }

        public static bool IsPinned(string moduleId)
        {
            return CanPin(moduleId) && Mixdeck().Pinned;
        }

        /// <summary>Pins it, or lets go of it, and remembers that.</summary>
        public static void TogglePin(string moduleId)
        {
            if (CanPin(moduleId))
            {
                MixdeckSettings settings = Mixdeck();
                settings.Pinned = !settings.Pinned;
                Runtime.ModuleSettingsStore.Save(ModuleIds.Mixdeck, settings);
            }
        }

        private static MixdeckSettings Mixdeck()
        {
            return Runtime.ModuleSettingsStore.Load(ModuleIds.Mixdeck, () => new MixdeckSettings());
        }
    }
}
