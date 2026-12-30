using System.Globalization;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules.Canvas;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Modules.Chrono;
using MosaicShell.Core.Modules.Inlay;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Modules.Phono;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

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
                .Choice(
                    "VolumePlace",
                    "Volume slider",
                    [new(TesseraVolumePlaces.Beside, "Beside the player"), new(TesseraVolumePlaces.Above, "Above the player")],
                    s => s.VolumePlace,
                    (s, v) => s.VolumePlace = v,
                    Live)
                .UnusedWhen(s => OnlyFor(s, StyleIds.Fluent))
                .Toggle("SplitPanels", "Gap between volume and player", s => s.SplitPanels, (s, v) => s.SplitPanels = v, Live)
                .UnusedWhen(s => OnlyFor(s, StyleIds.Fluent))
                .Toggle("ShowProgress", "Progress bar", s => s.ShowProgress, (s, v) => s.ShowProgress = v, Live)
                .UnusedWhen(s => OnlyFor(s, StyleIds.Fluent))
                .Choice(
                    "ArtworkPlace",
                    "Artwork",
                    [new(TesseraArtworkPlaces.Left, "Left"), new(TesseraArtworkPlaces.Right, "Right")],
                    s => s.ArtworkPlace,
                    (s, v) => s.ArtworkPlace = v,
                    Live)
                .UnusedWhen(s => OnlyFor(s, StyleIds.Fluent))
                .Choice(
                    "BarShape",
                    "Volume bar shape",
                    [
                        new(TesseraBarShapes.Pill, "Pill"),
                        new(TesseraBarShapes.Wide, "Wide"),
                        new(TesseraBarShapes.Square, "Square"),
                        new(TesseraBarShapes.Circle, "Circle"),
                    ],
                    s => s.BarShape,
                    (s, v) => s.BarShape = v,
                    Live)
                .UnusedWhen(s => OnlyFor(s, StyleIds.Meter))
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

        private static string? OnlyFor(TesseraSettings settings, string style)
        {
            return StyleIds.Normalize(settings.Style) == style ? null : $"Only the {StyleIds.DisplayName(style)} style uses it.";
        }

        private static ModuleSettingsSchema Mixdeck()
        {
            static string? NoCard(MixdeckSettings s)
            {
                return s.Style == MixdeckLook.FullScreen ? "Full screen has no card." : null;
            }

            return ModuleSettingsSchema.For<MixdeckSettings>(ModuleIds.Mixdeck)
                .Section("Look")
                .Style(s => s.Style, MixdeckLook.Choose, Live)
                .Background()
                .UnusedWhen(NoCard)
                .Toggle("Light", "Light card", s => s.Light, (s, v) => s.Light = v, Live)
                .UnusedWhen(NoCard)
                .Toggle("ColourIcons", "App icons in colour", s => s.ColourIcons, (s, v) => s.ColourIcons = v, Live)
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .UnusedWhen(NoCard)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens the mixer from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Toggle("Pinned", "Keep open when you click elsewhere", s => s.Pinned, (s, v) => s.Pinned = v, Live)
                .UnusedWhen(s => s.Style == MixdeckLook.FullScreen ? "Full screen closes with a click beside the levels." : null)
                .Build();
        }

        private static ModuleSettingsSchema Inlay()
        {
            return ModuleSettingsSchema.For<InlaySettings>(ModuleIds.Inlay)
                .Section("Look")
                .Background()
                .Toggle("Light", "Light card", s => s.Light, (s, v) => s.Light = v, Live)
                .WholeNumber("AccentTint", "Accent tint", 0, 100, 5, "%", s => s.AccentTint, (s, v) => s.AccentTint = v, Live)
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Toggle("StartSmall", "Only the search field until you type", s => s.StartSmall, (s, v) => s.StartSmall = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens the launcher from any app.")
                .Toggle("SkipFullScreen", "Ignore the shortcut while an app is full screen", s => s.SkipFullScreen, (s, v) => s.SkipFullScreen = v, Live)
                .Choice(
                    "OnMainScreen",
                    "Open on",
                    [new("False", "The screen in use"), new("True", "The main screen")],
                    s => s.OnMainScreen.ToString(),
                    (s, v) => s.OnMainScreen = v == bool.TrueString,
                    Live)
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Toggle("EscClearsFirst", "Esc empties the search first", s => s.EscClearsFirst, (s, v) => s.EscClearsFirst = v, Live)
                .Choice(
                    "KeepSearchSeconds",
                    "Keep the last search",
                    [new("0", "No"), new("10", "For 10 seconds"), new("30", "For 30 seconds"), new("90", "For 90 seconds")],
                    s => s.KeepSearchSeconds.ToString(CultureInfo.InvariantCulture),
                    (s, v) => s.KeepSearchSeconds = int.Parse(v, CultureInfo.InvariantCulture),
                    Live)
                .Section("What it finds")
                .Toggle("LearnsUse", "Put what you use most first", s => s.LearnsUse, (s, v) => s.LearnsUse = v, Live,
                    "The count stays on this computer. Turning this off deletes it.")
                .Choice(
                    "SearchEngine",
                    "Search the web with",
                    [.. WebSearch.Names.Select(name => new SettingOption(name, name))],
                    s => s.SearchEngine,
                    (s, v) => s.SearchEngine = v,
                    Live)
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
            IReadOnlyList<SettingOption> lines =
            [
                new(SlateLines.None, "Nothing"),
                new(SlateLines.Time, "Time"),
                new(SlateLines.Date, "Date"),
                new(SlateLines.Greeting, "Greeting"),
                new(SlateLines.Idle, "How long you have been away"),
                new(SlateLines.Battery, "Battery"),
            ];
            static string? TimeIsTheClock(SlateSettings s, string line)
            {
                return line == SlateLines.Time && SlateStyles.IsClock(s.Style) ? "the clock shows it" : null;
            }

            static string? OnlyForBase(SlateSettings s)
            {
                return s.Style == SlateStyles.Base ? null : $"Not used by {s.Style}.";
            }

            return ModuleSettingsSchema.For<SlateSettings>(ModuleIds.Slate)
                .Section("Look")
                .Style(s => s.Style, (s, v) => SlatePreset.For(v).ApplyTo(s), Live)
                .Picture("Picture", "Picture", s => s.Picture, (s, v) => s.Picture = v, Live, "Shown by the String, CoreUI and Picture styles.")
                .UnusedWhen(s => SlateStyles.ShowsPicture(s.Style) ? null : $"Not used by {s.Style}.")
                .Color("AccentColor", "Accent colour", SlateSettings.DefaultTextColor, s => s.AccentColor, (s, v) => s.AccentColor = v, Live)
                .Color("TextColor", "Text colour", SlateSettings.DefaultTextColor, s => s.TextColor, (s, v) => s.TextColor = v, Live)
                .Color("BackgroundColor", "Background colour", "#121212", s => s.BackgroundColor, (s, v) => s.BackgroundColor = v, Live)
                .WholeNumber("BackgroundStrength", "Background strength", 0, 100, 1, "%", s => s.BackgroundStrength, (s, v) => s.BackgroundStrength = v, Live)
                .Toggle("BlurDesktop", "Blur the desktop behind it", s => s.BlurDesktop, (s, v) => s.BlurDesktop = v, Live)
                .Section("Clock")
                .Choice(
                    "ClockLayout",
                    "Layout",
                    [new(SlateClockLayouts.Stacked, "Hour above minutes"), new(SlateClockLayouts.OneLine, "One line")],
                    s => s.ClockLayout,
                    (s, v) => s.ClockLayout = v,
                    Live)
                .UnusedWhen(OnlyForBase)
                .Choice(
                    "ClockWeight",
                    "Digits",
                    [
                        new(SlateClockWeights.Mixed, "Bold hour, light minutes"),
                        new(SlateClockWeights.Light, "Light"),
                        new(SlateClockWeights.Bold, "Bold"),
                    ],
                    s => s.ClockWeight,
                    (s, v) => s.ClockWeight = v,
                    Live)
                .UnusedWhen(OnlyForBase)
                .WholeNumber(
                    "ClockSize", "Size", SlateSettings.MinClockSize, SlateSettings.MaxClockSize, 5, "%", s => s.ClockSize, (s, v) => s.ClockSize = v, Live)
                .UnusedWhen(OnlyForBase)
                .Choice(
                    "ClockPlace",
                    "Position",
                    [
                        new(SlateClockPlaces.Centre, "Middle"),
                        new(SlateClockPlaces.TopLeft, "Top left"),
                        new(SlateClockPlaces.TopRight, "Top right"),
                        new(SlateClockPlaces.BottomLeft, "Bottom left"),
                        new(SlateClockPlaces.BottomRight, "Bottom right"),
                    ],
                    s => s.ClockPlace,
                    (s, v) => s.ClockPlace = v,
                    Live)
                .UnusedWhen(OnlyForBase)
                .Section("Text")
                .Choice("FirstLine", "First line", lines, s => s.FirstLine, (s, v) => s.FirstLine = v, Live)
                .OptionUnusableWhen(TimeIsTheClock)
                .Choice("SecondLine", "Second line", lines, s => s.SecondLine, (s, v) => s.SecondLine = v, Live)
                .OptionUnusableWhen(TimeIsTheClock)
                .Toggle("TwentyFourHour", "24-hour clock", s => s.TwentyFourHour, (s, v) => s.TwentyFourHour = v, Live)
                .UnusedWhen(s => s.Style == SlateStyles.String ? "String writes the time in words." : null)
                .Choice(
                    "ClockOn",
                    "Show the clock on",
                    [
                        new(SlateScreens.Main, "Main screen"),
                        new(SlateScreens.Second, "Second screen"),
                        new(SlateScreens.Third, "Third screen"),
                        new(SlateScreens.Every, "Every screen"),
                    ],
                    s => s.ClockOn,
                    (s, v) => s.ClockOn = v,
                    Live,
                    "The background always covers every screen.")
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
                .Toggle(
                    "NotWhileMediaPlays",
                    "Not while media plays",
                    s => s.NotWhileMediaPlays,
                    (s, v) => s.NotWhileMediaPlays = v,
                    Live,
                    "Stays hidden while any player is playing, music included.")
                .Toggle("Paused", "Paused", s => s.Paused, (s, v) => s.Paused = v, Live, "Does not show by itself. The shortcut below still shows it.")
                .Section("Shortcuts")
                .OptionalHotkey("ShowNowGesture", "Show it now", s => s.ShowNowGesture, (s, v) => s.ShowNowGesture = v)
                .OptionalHotkey("PauseGesture", "Pause or resume", s => s.PauseGesture, (s, v) => s.PauseGesture = v)
                .Build();
        }

        private static ModuleSettingsSchema Chord()
        {
            return ModuleSettingsSchema.For<ChordSettings>(ModuleIds.Chord)
                .Section("Look")
                .Style(s => s.Style, (s, v) => s.Style = v, Live)
                .Background()
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Section("Opening and closing")
                .Hotkey("HotkeyGesture", "Shortcut", s => s.HotkeyGesture, (s, v) => s.HotkeyGesture = v, "Opens your actions from any app.")
                .Toggle("CloseOnEscape", "Close with Esc", s => s.CloseOnEscape, (s, v) => s.CloseOnEscape = v, Live)
                .Section("Actions")
                .ActionList(
                    "Actions",
                    "Actions",
                    s => s.Actions.Select(a => new SettingPair(a.Name, a.Target, a.Shortcut)),
                    (s, v) => s.Actions = [.. v.Select(p => new ChordAction { Name = p.Name, Target = p.Value, Shortcut = p.Shortcut ?? "" })],
                    ReArm,
                    "Each one opens an app, a file or a link. With a shortcut of its own, it opens from anywhere.",
                    shortcuts: true)
                .Choice(
                    "Notice",
                    "When a shortcut opens one",
                    [new(ChordNotices.Bottom, "Show its name at the bottom"), new(ChordNotices.Centre, "Show its name in the middle"), new(ChordNotices.Side, "Show its name at the side"), new(ChordNotices.None, "Show nothing")],
                    s => s.Notice,
                    (s, v) => s.Notice = v,
                    Live)
                .Build();
        }

        private static ModuleSettingsSchema Substrate()
        {
            return ModuleSettingsSchema.For<SubstrateSettings>(ModuleIds.Substrate)
                .Section("Look")
                .Toggle("Light", "Light cards", s => s.Light, (s, v) => s.Light = v, Live)
                .Toggle("BlurDesktop", "Blur the desktop", s => s.BlurDesktop, (s, v) => s.BlurDesktop = v, Live, "Where the system can. It is dimmed either way.")
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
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
                .Style(s => s.Style, (s, v) => ChronoPreset.For(v).ApplyTo(s), Live)
                .Background()
                .Color("TextColor", "Colour", ChronoSettings.DefaultColor, s => s.TextColor, (s, v) => s.TextColor = v, Live)
                .Color("AccentColor", "Second colour", ChronoSettings.DefaultColor, s => s.AccentColor, (s, v) => s.AccentColor = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.AccentColor is not null) ?? (s.UseSystemAccent ? "The system accent is used instead." : null))
                .Toggle("UseSystemAccent", "Second colour from the system accent", s => s.UseSystemAccent, (s, v) => s.UseSystemAccent = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.AccentColor is not null))
                .Color("FillColor", "Pill colour", ChronoSettings.DefaultFillColor, s => s.FillColor, (s, v) => s.FillColor = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.Turns))
                .Toggle("Shadow", "Shadow", s => s.Shadow, (s, v) => s.Shadow = v, Live)
                .Toggle("Upright", "Upright", s => s.Upright, (s, v) => s.Upright = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.Turns))
                .WholeNumber("Scale", "Overall size", ChronoSettings.MinScale, ChronoSettings.MaxScale, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Section("Time")
                .Toggle("TwentyFourHour", "24-hour clock", s => s.TwentyFourHour, (s, v) => s.TwentyFourHour = v, Live)
                .UnusedWhen(s => s.Style is "Text" or "Light" ? $"{s.Style} says the time in words." : s.Style == "Graph" && s.Digits == ChronoDigits.None ? "Graph shows no digits." : null)
                .Toggle("ShowSeconds", "Show seconds", s => s.ShowSeconds, (s, v) => s.ShowSeconds = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.HasSeconds))
                .Toggle("ShowDate", "Show the date", s => s.ShowDate, (s, v) => s.ShowDate = v, Live)
                .UnusedWhen(s => NotWith(s, p => p.HasDate))
                .Toggle("DateAbove", "Date above the time", s => s.DateAbove, (s, v) => s.DateAbove = v, Live)
                .UnusedWhen(s => s.Style != "Smart" ? NotWith(s, _ => false) : s.ShowDate ? null : "The date is off.")
                .Choice(
                    "RingAround",
                    "Arc around",
                    [new(ChronoRings.Clock, "The time and date"), new(ChronoRings.Date, "Only the date, under the time")],
                    s => s.RingAround,
                    (s, v) => s.RingAround = v,
                    Live)
                .UnusedWhen(s => NotWith(s, p => p.Id == "Arc"))
                .Choice(
                    "Digits",
                    "Digital time",
                    [new(ChronoDigits.None, "None"), new(ChronoDigits.Inside, "Inside the clock"), new(ChronoDigits.Below, "Below the clock")],
                    s => s.Digits,
                    (s, v) => s.Digits = v,
                    Live)
                .UnusedWhen(s => NotWith(s, p => p.Id == "Graph"))
                .Toggle(
                    "SmoothMotion",
                    "Smooth motion",
                    s => s.SmoothMotion,
                    (s, v) => s.SmoothMotion = v,
                    Live,
                    description: "Off moves the clock once a second, which uses less power.")
                .UnusedWhen(s => NotWith(s, p => p.Moves))
                .Build();
        }

        private static string? NotWith(ChronoSettings settings, Func<ChronoPreset, bool> uses)
        {
            return uses(ChronoPreset.For(settings.Style)) ? null : $"The {settings.Style} style does not use it.";
        }

        /// <summary>The row every widget has for what is behind it.</summary>
        private static ModuleSettingsSchemaBuilder<T> Background<T>(this ModuleSettingsSchemaBuilder<T> page)
            where T : class, IWidgetSettings, new()
        {
            return page
                .Choice(
                    "Background",
                    "Background",
                    [
                        new(WidgetBackgrounds.None, "None"),
                        new(WidgetBackgrounds.Solid, "Solid"),
                        new(WidgetBackgrounds.Frosted, "Frosted"),
                        new(WidgetBackgrounds.Native, "Native Translucency"),
                    ],
                    s => s.Background,
                    (s, v) => s.Background = v,
                    Live)
                .OptionUnusableWhen((_, choice) =>
                    WidgetBackgroundPolicy.WhyNot(choice, TesseraNativeTranslucencySignOffPolicy.HubOffersNativeTranslucency));
        }

        private static ModuleSettingsSchema Phono()
        {
            return ModuleSettingsSchema.For<PhonoSettings>(ModuleIds.Phono)
                .Section("Look")
                .Style(s => s.Style, PhonoLook.Choose, Live)
                .Background()
                .Toggle(
                    "CoverColors",
                    "Colours from the cover",
                    s => s.CoverColors,
                    (s, v) => s.CoverColors = v,
                    Live,
                    description: "Off uses the background above and the system accent.")
                .Toggle("RoundCover", "Round cover", s => s.RoundCover, (s, v) => s.RoundCover = v, Live)
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Section("What to show")
                .Toggle("ShowArtist", "Artist", s => s.ShowArtist, (s, v) => s.ShowArtist = v, Live)
                .Toggle("ShowProgress", "Progress", s => s.ShowProgress, (s, v) => s.ShowProgress = v, Live)
                .Build();
        }

        private static ModuleSettingsSchema Pulse()
        {
            return ModuleSettingsSchema.For<PulseSettings>(ModuleIds.Pulse)
                .Section("Look")
                .Style(s => s.Style, (s, v) => PulsePreset.For(v).ApplyTo(s), Live)
                .Background()
                .Choice(
                    "VisualizerType",
                    "Shape",
                    [
                        new(PulseShapes.Bar, "Bars"),
                        new(PulseShapes.Round, "Circle"),
                        new(PulseShapes.Wave, "Waves"),
                        new(PulseShapes.Orb, "Orb"),
                        new(PulseShapes.Mosaic, "Mosaic"),
                    ],
                    s => s.VisualizerType,
                    (s, v) => s.VisualizerType = v,
                    Live)
                .UnusedWhen(s => PulsePreset.For(s.Style).IsItsShape ? $"{s.Style} is a shape of its own. Other styles can be bars or a circle." : null)
                .OptionUnusableWhen((s, shape) => PulsePreset.All.FirstOrDefault(p => p.IsItsShape && p.Shape == shape) is { } only && only.Id != s.Style
                    ? $"the {only.Id} style"
                    : null)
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
                        new(PulsePalettes.Aurora, "Teal to violet"),
                        new(PulsePalettes.Neon, "Teal, pink and orange"),
                        new(PulsePalettes.Custom, "Custom"),
                    ],
                    s => s.Palette,
                    (s, v) => s.Palette = v,
                    Live)
                .Color("FirstColor", "First colour", PulseSettings.DefaultFirstColor, s => s.FirstColor, (s, v) => s.FirstColor = v, Live)
                .UnusedWhen(OnlyForCustomColours)
                .Color("LastColor", "Last colour", PulseSettings.DefaultLastColor, s => s.LastColor, (s, v) => s.LastColor = v, Live)
                .UnusedWhen(OnlyForCustomColours)
                .Toggle("FadeWithLoudness", "Fade what is quiet", s => s.FadeWithLoudness, (s, v) => s.FadeWithLoudness = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars, circles and mosaics", PulseShapes.Bar, PulseShapes.Round, PulseShapes.Mosaic))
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
                .WholeNumber("Scale", "Overall size", PulseSettings.MinScale, PulseSettings.MaxScale, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .WholeNumber("Bands", "Detail", PulseSettings.MinBands, PulseSettings.MaxBands, 1, "bars", s => s.Bands, (s, v) => s.Bands = v, Live)
                .WholeNumber("Height", "Height", 0, PulseSettings.MaxHeight, 10, "px", s => s.Height, (s, v) => s.Height = v, Live)
                .WholeNumber(
                    "BarWidth", "Bar width", PulseSettings.MinBarWidth, PulseSettings.MaxBarWidth, 1, "px", s => s.BarWidth, (s, v) => s.BarWidth = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars and circles", PulseShapes.Bar, PulseShapes.Round))
                .WholeNumber("Gap", "Gap", 0, PulseSettings.MaxGap, 1, "px", s => s.Gap, (s, v) => s.Gap = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars and mosaics", PulseShapes.Bar, PulseShapes.Mosaic))
                .WholeNumber("Rounding", "Rounded corners", 0, PulseSettings.MaxRounding, 1, "px", s => s.Rounding, (s, v) => s.Rounding = v, Live)
                .UnusedWhen(s => OnlyFor(s, "bars and mosaics", PulseShapes.Bar, PulseShapes.Mosaic))
                .WholeNumber(
                    "Radius", "Circle radius", PulseSettings.MinRadius, PulseSettings.MaxRadius, 5, "px", s => s.Radius, (s, v) => s.Radius = v, Live)
                .UnusedWhen(s => OnlyFor(s, "circles and orbs", PulseShapes.Round, PulseShapes.Orb))
                .WholeNumber(
                    "WaveWidth", "Width", PulseSettings.MinWaveWidth, PulseSettings.MaxWaveWidth, 20, "px", s => s.WaveWidth, (s, v) => s.WaveWidth = v, Live)
                .UnusedWhen(s => OnlyFor(s, "waves and mosaics", PulseShapes.Wave, PulseShapes.Mosaic))
                .Section("Outer corners")
                .Choice(
                    "Corners",
                    "Adjust",
                    [new(PulseCorners.Same, "All corners together"), new(PulseCorners.Each, "Corner by corner (advanced)")],
                    s => s.Corners,
                    (s, v) =>
                    {
                        s.Corners = v;
                        s.RoundCornersAlike(s.CornerTopLeft);
                    },
                    Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .WholeNumber("CornerAll", "Roundness", 0, PulseSettings.MaxCorner, 5, "%", s => s.CornerTopLeft, (s, v) => s.RoundCornersAlike(v), Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .ShownWhen(s => s.Corners == PulseCorners.Same)
                .WholeNumber("CornerTopLeft", "Top left", 0, PulseSettings.MaxCorner, 5, "%", s => s.CornerTopLeft, (s, v) => s.CornerTopLeft = v, Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .ShownWhen(s => s.Corners == PulseCorners.Each)
                .WholeNumber("CornerTopRight", "Top right", 0, PulseSettings.MaxCorner, 5, "%", s => s.CornerTopRight, (s, v) => s.CornerTopRight = v, Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .ShownWhen(s => s.Corners == PulseCorners.Each)
                .WholeNumber("CornerBottomLeft", "Bottom left", 0, PulseSettings.MaxCorner, 5, "%", s => s.CornerBottomLeft, (s, v) => s.CornerBottomLeft = v, Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .ShownWhen(s => s.Corners == PulseCorners.Each)
                .WholeNumber("CornerBottomRight", "Bottom right", 0, PulseSettings.MaxCorner, 5, "%", s => s.CornerBottomRight, (s, v) => s.CornerBottomRight = v, Live)
                .UnusedWhen(s => OnlyFor(s, "mosaics", PulseShapes.Mosaic))
                .ShownWhen(s => s.Corners == PulseCorners.Each)
                .Section("Sound")
                .WholeNumber("Sensitivity", "Sensitivity", 0, 100, 1, "%", s => s.Sensitivity, (s, v) => s.Sensitivity = v, Live)
                .WholeNumber("FallMs", "Falls over", 0, PulseSettings.MaxFallMs, 10, "ms", s => s.FallMs, (s, v) => s.FallMs = v, Live)
                .WholeNumber("Smoothing", "Blend with neighbours", 0, PulseSettings.MaxSmoothing, 1, "bars", s => s.Smoothing, (s, v) => s.Smoothing = v, Live)
                .Section("Behaviour")
                .Toggle("OnlyWhilePlaying", "Show only while media plays", s => s.OnlyWhilePlaying, (s, v) => s.OnlyWhilePlaying = v, Live)
                .Toggle("HideInSilence", "Invisible when there is no sound", s => s.HideInSilence, (s, v) => s.HideInSilence = v, Live)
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
                .Style(s => s.Style, CanvasLook.Choose, Live)
                .Background()
                .Toggle("Compact", "Compact", s => s.Compact, (s, v) => s.Compact = v, Live, "Only the figures.")
                .Choice(
                    "Minutes",
                    "Time shown",
                    [.. CanvasFigures.Spans.Select(static m => new SettingOption(m.ToString(CultureInfo.InvariantCulture), "L" + CanvasFigures.Span(m)[1..]))],
                    s => s.Minutes.ToString(CultureInfo.InvariantCulture),
                    (s, v) => s.Minutes = int.Parse(v, CultureInfo.InvariantCulture),
                    Live,
                    "How far back the CPU and memory lines go.")
                .UnusedWhen(s => s.Style != CanvasLook.Trend ? "Only the Trend style uses it." : s.Compact ? "Compact leaves the lines out." : null)
                .Toggle("AlignRight", "Align to the right", s => s.AlignRight, (s, v) => s.AlignRight = v, Live)
                .UnusedWhen(s => s.Style == CanvasLook.Plain ? null : "Only the Plain style uses it.")
                .WholeNumber("Corner", "Rounded corners", 0, WidgetScale.CardMaxCorner, 1, "px", s => s.Corner, (s, v) => s.Corner = v, Live)
                .WholeNumber("Scale", "Overall size", WidgetScale.CardMin, WidgetScale.CardMax, 5, "%", s => s.Scale, (s, v) => s.Scale = v, Live)
                .Section("What to show")
                .Toggle("ShowHost", "Computer name", s => s.ShowHost, (s, v) => s.ShowHost = v, Live)
                .UnusedWhen(s => s.Compact ? "Compact leaves it out." : null)
                .Toggle("ShowCpu", "CPU", s => s.ShowCpu, (s, v) => s.ShowCpu = v, Live)
                .Toggle("ShowRam", "Memory", s => s.ShowRam, (s, v) => s.ShowRam = v, Live)
                .Toggle("ShowDisk", "Drives", s => s.ShowDisk, (s, v) => s.ShowDisk = v, Live)
                .Build();
        }
    }
}
