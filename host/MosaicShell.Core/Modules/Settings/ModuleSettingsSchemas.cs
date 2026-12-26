using MosaicShell.Core.Capabilities;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Settings
{
    /// <summary>
    /// The module pages the Hub draws from a schema. Tessera has its own property: its page also needs the slots only
    /// the Hub can fill.
    /// </summary>
    public static class ModuleSettingsSchemas
    {
        private const SettingApplyEffect Live = SettingApplyEffect.Live;
        private const SettingApplyEffect ReArm = SettingApplyEffect.ReArm;
        private const SettingApplyEffect Relaunch = SettingApplyEffect.RelaunchWidget;

        private static readonly IReadOnlyList<ModuleSettingsSchema> All =
        [
            Mixdeck(),
            Inlay(),
            Slate(),
            Chord(),
            Substrate(),
            Chrono(),
            Phono(),
            Pulse(),
            Canvas(),
        ];

        /// <summary>
        /// Tessera's page: Look, Motion, Position, What to show, Timing, Advanced. Its richer controls are custom slots
        /// the Hub fills, so it is not in <see cref="GenericModuleIds"/>.
        /// </summary>
        public static ModuleSettingsSchema Tessera { get; } = BuildTessera();

        /// <summary>The modules with a schema page, in catalog order.</summary>
        public static IReadOnlyList<string> GenericModuleIds { get; } = [.. All.Select(s => s.ModuleId)];

        /// <summary>
        /// The page for a module: a built-in's own, else the one an installed manifest declares. Built-ins win on an id
        /// collision, as their factories do.
        /// </summary>
        public static bool TryGet(string moduleId, out ModuleSettingsSchema? schema)
        {
            schema = All.FirstOrDefault(s => s.ModuleId.Equals(moduleId, StringComparison.OrdinalIgnoreCase))
                ?? (ModuleCatalog.IsBundled(moduleId) || ModuleManifest.TryLoad(moduleId) is not ModuleManifest manifest
                    ? null
                    : ManifestSettingsSchema.From(manifest));
            return schema is not null;
        }

        private static ModuleSettingsSchema BuildTessera()
        {
            return ModuleSettingsSchema.For<TesseraSettings>(ModuleIds.Tessera)
                .Section("Look")
                .Custom("Style", "TesseraLook", "Style", Live)
                .Custom("AccentColor", "TesseraAccent", "Accent colour", Live)
                .Custom("Material", "TesseraMaterial", "Material", Live)
                .WholeNumber(
                    "FlyoutScalePercent",
                    "Size",
                    min: 50,
                    max: 150,
                    step: 5,
                    unit: "%",
                    s => s.FlyoutScalePercent,
                    (s, v) => s.FlyoutScalePercent = v,
                    Live)
                .Section("Motion")
                .Custom("Motion", "TesseraMotion", "How it arrives and leaves", Live)
                .Section("Position")
                .Custom("Position", "TesseraPosition", "Where it shows", Live)
                .WholeNumber(
                    "Inset",
                    "Distance from the edge",
                    min: 0,
                    max: FlyoutAnchor.MaxPad,
                    step: 1,
                    unit: "px",
                    s => s.XPad,
                    (s, v) =>
                    {
                        s.XPad = v;
                        s.YPad = v;
                    },
                    Live)
                .Section("What to show")
                .Toggle("EnableMediaFlyouts", "Media", s => s.EnableMediaFlyouts, (s, v) => s.EnableMediaFlyouts = v, ReArm,
                    "When a track starts, pauses or changes.")
                .Toggle("ShowMediaStripOnVolume", "Media controls on the volume pop-up", s => s.ShowMediaStripOnVolume,
                    (s, v) => s.ShowMediaStripOnVolume = v, ReArm)
                .Toggle("EnableLockFlyouts", "Caps Lock, Num Lock and Scroll Lock", s => s.EnableLockFlyouts,
                    (s, v) => s.EnableLockFlyouts = v, ReArm)
                .Toggle("EnableFlightFlyouts", "Airplane mode", s => s.EnableFlightFlyouts, (s, v) => s.EnableFlightFlyouts = v, ReArm)
                .Section("Timing")
                .Number(
                    "StaysFor",
                    "Stays for",
                    min: 0.5,
                    max: 20,
                    step: 0.5,
                    unit: "s",
                    s => s.AutoDismissMs / 1000.0,
                    (s, v) => s.AutoDismissMs = (int)Math.Round(v * 1000),
                    Live,
                    "After the last change. It stays while the pointer is over it.")
                .Section("Advanced")
                .Toggle("UseFocusDim", "Dim the desktop behind it", s => s.UseFocusDim, (s, v) => s.UseFocusDim = v, Live,
                    "A very light dim on its screen. Clicks still go through.")
                .Custom("VolumeKeys", "TesseraVolumeKeys", "Volume keys", ReArm)
                .Build();
        }

        private static ModuleSettingsSchema Mixdeck()
        {
            return ModuleSettingsSchema.For<MixdeckSettings>(ModuleIds.Mixdeck)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Choice(
                    "ColorScheme",
                    "Colours",
                    [
                        new("Default", "Match the style"),
                        new("Dark", "Dark"),
                        new("Light", "Light"),
                        new("Accent", "Accent"),
                        new("Frost", "Frost"),
                        new("Midnight", "Midnight"),
                        new("Sunset", "Sunset"),
                    ],
                    s => s.ColorScheme,
                    (s, v) => s.ColorScheme = v,
                    Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens the mixer from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Build();
        }

        private static ModuleSettingsSchema Inlay()
        {
            return ModuleSettingsSchema.For<InlaySettings>(ModuleIds.Inlay)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens the launcher from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Section("Pinned apps")
                .TextList(
                    "Pins",
                    "Pinned apps",
                    new InlaySettings().Pins,
                    s => s.Pins,
                    (s, v) => s.Pins = v,
                    Live,
                    "Shown first, before you type.")
                .Build();
        }

        private static ModuleSettingsSchema Slate()
        {
            return ModuleSettingsSchema.For<SlateSettings>(ModuleIds.Slate)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Section("When it shows")
                .WholeNumber(
                    "IdleSeconds",
                    "Show after no input for",
                    min: 30,
                    max: 3600,
                    step: 30,
                    unit: "s",
                    s => s.IdleSeconds,
                    (s, v) => s.IdleSeconds = v,
                    ReArm)
                .Toggle(
                    "HideOnFullscreen",
                    "Not over a full-screen app",
                    s => s.HideOnFullscreen,
                    (s, v) => s.HideOnFullscreen = v,
                    ReArm,
                    "Stays hidden while a video or game fills the screen.",
                    DesktopFeature.FullscreenProbe)
                .Build();
        }

        private static ModuleSettingsSchema Chord()
        {
            return ModuleSettingsSchema.For<ChordSettings>(ModuleIds.Chord)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens your actions from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Section("Actions")
                .ActionList(
                    "Actions",
                    "Actions",
                    s => s.Actions.Select(a => new SettingPair(a.Name, a.Target)),
                    (s, v) => s.Actions = [.. v.Select(p => new ChordAction { Name = p.Name, Target = p.Value })],
                    Live,
                    "Each one opens an app, a file or a link.")
                .Build();
        }

        private static ModuleSettingsSchema Substrate()
        {
            return ModuleSettingsSchema.For<SubstrateSettings>(ModuleIds.Substrate)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens the quick settings from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Section("What to show")
                .Toggle("ShowMute", "Mute button", s => s.ShowMute, (s, v) => s.ShowMute = v, Live)
                .Build();
        }

        private static ModuleSettingsSchema Chrono()
        {
            return ModuleSettingsSchema.For<ChronoSettings>(ModuleIds.Chrono)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Relaunch)
                .Section("Time")
                .Toggle("TwentyFourHour", "24-hour clock", s => s.TwentyFourHour, (s, v) => s.TwentyFourHour = v, Relaunch)
                .Toggle("ShowSeconds", "Show seconds", s => s.ShowSeconds, (s, v) => s.ShowSeconds = v, Relaunch)
                .Build();
        }

        private static ModuleSettingsSchema Phono()
        {
            return ModuleSettingsSchema.For<PhonoSettings>(ModuleIds.Phono)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Relaunch)
                .Section("What to show")
                .Toggle("ShowArtist", "Artist", s => s.ShowArtist, (s, v) => s.ShowArtist = v, Relaunch)
                .Build();
        }

        private static ModuleSettingsSchema Pulse()
        {
            return ModuleSettingsSchema.For<PulseSettings>(ModuleIds.Pulse)
                .Section("Look")
                .Style(s => s.Style, (s, v) => PulsePreset.For(v).ApplyTo(s), Live)
                .Choice(
                    "VisualizerType",
                    "Shape",
                    [new(PulseShapes.Bar, "Bars"), new(PulseShapes.Round, "Circle"), new(PulseShapes.Wave, "Waves")],
                    s => s.VisualizerType,
                    (s, v) => s.VisualizerType = v,
                    Live)
                .OptionUnusableWhen((s, shape) => PulsePreset.For(s.Style).CanBe(shape) ? null : "not with " + s.Style)
                .Choice(
                    "Palette",
                    "Colours",
                    [
                        new(PulsePalettes.Accent, "System accent"),
                        new(PulsePalettes.White, "White"),
                        new(PulsePalettes.Ice, "White to blue"),
                        new(PulsePalettes.Ember, "Orange to purple"),
                        new(PulsePalettes.Flame, "Red and orange"),
                        new(PulsePalettes.Red, "Red"),
                        new(PulsePalettes.Rainbow, "Rainbow"),
                        new(PulsePalettes.Custom, "Custom"),
                    ],
                    s => s.Palette,
                    (s, v) => s.Palette = v,
                    Live)
                .Color("FirstColor", "First colour", PulseSettings.DefaultFirstColor, s => s.FirstColor, (s, v) => s.FirstColor = v, Live)
                .UnusedWhen(OnlyForCustomColours)
                .Color("LastColor", "Last colour", PulseSettings.DefaultLastColor, s => s.LastColor, (s, v) => s.LastColor = v, Live)
                .UnusedWhen(OnlyForCustomColours)
                .Toggle("FadeWithLoudness", "Fade quiet bars", s => s.FadeWithLoudness, (s, v) => s.FadeWithLoudness = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars and circles", PulseShapes.Bar, PulseShapes.Round))
                .Choice(
                    "Mirror",
                    "Mirror",
                    [
                        new(PulseMirrors.None, "Off"),
                        new(PulseMirrors.Horizontal, "Left and right"),
                        new(PulseMirrors.Vertical, "Top and bottom"),
                        new(PulseMirrors.Both, "All four ways"),
                        new(PulseMirrors.Reflection, "Reflection"),
                    ],
                    s => s.Mirror,
                    (s, v) => s.Mirror = v,
                    Live)
                .UnusedWhen(s => OnlyFor(s, "bars", PulseShapes.Bar))
                .Section("Size")
                .WholeNumber("Bands", "Detail", PulseSettings.MinBands, PulseSettings.MaxBands, 1, "bars", s => s.Bands, (s, v) => s.Bands = v, Live)
                .WholeNumber("Height", "Height", 0, PulseSettings.MaxHeight, 10, "px", s => s.Height, (s, v) => s.Height = v, Live)
                .WholeNumber(
                    "BarWidth", "Bar width", PulseSettings.MinBarWidth, PulseSettings.MaxBarWidth, 1, "px", s => s.BarWidth, (s, v) => s.BarWidth = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars and circles", PulseShapes.Bar, PulseShapes.Round))
                .WholeNumber("Gap", "Gap between bars", 0, PulseSettings.MaxGap, 1, "px", s => s.Gap, (s, v) => s.Gap = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars", PulseShapes.Bar))
                .WholeNumber("Rounding", "Rounded corners", 0, PulseSettings.MaxRounding, 1, "px", s => s.Rounding, (s, v) => s.Rounding = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars", PulseShapes.Bar))
                .WholeNumber(
                    "Radius", "Circle radius", PulseSettings.MinRadius, PulseSettings.MaxRadius, 5, "px", s => s.Radius, (s, v) => s.Radius = v, Live)
                .UnusedWhen(s => OnlyFor(s, "circles", PulseShapes.Round))
                .WholeNumber(
                    "WaveWidth", "Width", PulseSettings.MinWaveWidth, PulseSettings.MaxWaveWidth, 20, "px", s => s.WaveWidth, (s, v) => s.WaveWidth = v, Live)
                .UnusedWhen(s => OnlyFor(s, "waves", PulseShapes.Wave))
                .Section("Sound")
                .WholeNumber("Sensitivity", "Sensitivity", 0, 100, 1, "%", s => s.Sensitivity, (s, v) => s.Sensitivity = v, Live)
                .WholeNumber("FallMs", "Falls over", 0, PulseSettings.MaxFallMs, 10, "ms", s => s.FallMs, (s, v) => s.FallMs = v, Live)
                .WholeNumber("Smoothing", "Blend with neighbours", 0, PulseSettings.MaxSmoothing, 1, "bars", s => s.Smoothing, (s, v) => s.Smoothing = v, Live)
                .Section("Behaviour")
                .Toggle("OnlyWhilePlaying", "Show only while media plays", s => s.OnlyWhilePlaying, (s, v) => s.OnlyWhilePlaying = v, Live)
                .Build();
        }

        private static string? OnlyFor(PulseSettings settings, string what, params IReadOnlyList<string> shapes)
        {
            return shapes.Contains(settings.VisualizerType) ? null : $"Only for {what}.";
        }

        private static string? OnlyForCustomColours(PulseSettings settings)
        {
            return settings.Palette == PulsePalettes.Custom ? null : "Choose Custom under Colours to use it.";
        }

        private static ModuleSettingsSchema Canvas()
        {
            return ModuleSettingsSchema.For<CanvasSettings>(ModuleIds.Canvas)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Relaunch)
                .Section("What to show")
                .Toggle("ShowHost", "Computer name", s => s.ShowHost, (s, v) => s.ShowHost = v, Relaunch)
                .Toggle("ShowCpu", "CPU", s => s.ShowCpu, (s, v) => s.ShowCpu = v, Relaunch)
                .Toggle("ShowRam", "Memory", s => s.ShowRam, (s, v) => s.ShowRam = v, Relaunch)
                .Toggle("ShowDisk", "Disk", s => s.ShowDisk, (s, v) => s.ShowDisk = v, Relaunch)
                .Build();
        }
    }
}
