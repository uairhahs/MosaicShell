using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Widgets
{
    /// <summary>What a widget has behind it, as saved in <see cref="IWidgetSettings.Background"/>.</summary>
    public static class WidgetBackgrounds
    {
        /// <summary>Drawn straight onto the desktop.</summary>
        public const string None = "None";

        public const string Solid = "Solid";
        public const string Frosted = "Frosted";
        public const string Native = "NativeTranslucency";
    }

    /// <summary>The settings every built-in widget has.</summary>
    public interface IWidgetSettings
    {
        /// <summary>One of <see cref="WidgetBackgrounds"/>.</summary>
        string Background { get; set; }
    }

    /// <summary>A tile at a size the user can choose.</summary>
    public interface IScaledSettings
    {
        /// <summary>In percent.</summary>
        int Scale { get; set; }
    }

    /// <summary>A widget that draws itself at a size the user can drag.</summary>
    public interface IScaledWidgetSettings : IWidgetSettings, IScaledSettings;

    /// <summary>A tile on a card whose corners the user can round.</summary>
    public interface ICardSettings : IScaledSettings
    {
        /// <summary>In pixels at full size.</summary>
        int Corner { get; set; }
    }

    /// <summary>How a <see cref="WidgetBackgrounds"/> choice is drawn on this system.</summary>
    public enum WidgetBackdrop
    {
        None,
        Solid,

        /// <summary>The app's own frost, where the system has no blur.</summary>
        Frost,

        /// <summary>The frosted layers over the system's blur.</summary>
        FrostOverBlur,

        /// <summary>The system's blur under a plain veil.</summary>
        PlainOverBlur,
    }

    /// <summary>The widgets' backgrounds: the materials of Tessera's flyouts, or none.</summary>
    public static class WidgetBackgroundPolicy
    {
        /// <param name="choice">One of <see cref="WidgetBackgrounds"/>; anything else is Solid.</param>
        /// <param name="backend">What draws the blur here.</param>
        /// <param name="transparencyAllowed">The desktop's own transparency switch, which outranks the choice.</param>
        public static WidgetBackdrop Resolve(string choice, NativeTranslucencyBackend backend, bool transparencyAllowed)
        {
            bool blur = backend != NativeTranslucencyBackend.None;
            return choice switch
            {
                WidgetBackgrounds.None => WidgetBackdrop.None,
                WidgetBackgrounds.Frosted when transparencyAllowed => blur ? WidgetBackdrop.FrostOverBlur : WidgetBackdrop.Frost,
                WidgetBackgrounds.Native when transparencyAllowed => blur ? WidgetBackdrop.PlainOverBlur : WidgetBackdrop.Frost,
                _ => WidgetBackdrop.Solid,
            };
        }

        /// <summary>The saved choice; Solid for a widget MosaicShell does not ship.</summary>
        public static string ChoiceFor(string moduleId)
        {
            IWidgetSettings? settings = moduleId switch
            {
                ModuleIds.Chrono => ModuleSettingsStore.Load(moduleId, () => new ChronoSettings()),
                ModuleIds.Phono => ModuleSettingsStore.Load(moduleId, () => new PhonoSettings()),
                ModuleIds.Pulse => ModuleSettingsStore.Load(moduleId, () => new PulseSettings()),
                ModuleIds.Canvas => ModuleSettingsStore.Load(moduleId, () => new CanvasSettings()),
                ModuleIds.Mixdeck => ModuleSettingsStore.Load(moduleId, () => new MixdeckSettings()),
                ModuleIds.Chord => ModuleSettingsStore.Load(moduleId, () => new ChordSettings()),
                ModuleIds.Inlay => ModuleSettingsStore.Load(moduleId, () => new InlaySettings()),
                _ => null,
            };
            return settings?.Background ?? WidgetBackgrounds.Solid;
        }

        /// <summary>Why <paramref name="choice"/> cannot be picked here, or null.</summary>
        public static string? WhyNot(string choice, bool nativeOffered)
        {
            return choice == WidgetBackgrounds.Native && !nativeOffered ? "needs the system's blur" : null;
        }
    }
}
