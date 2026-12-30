using System.Text.Json.Serialization;
using MosaicShell.Core.Modules;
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

namespace MosaicShell.Core.Settings
{
    /// <summary>
    /// Chrono's clock. Choosing a style fills in its colours (<see cref="ChronoPreset"/>); each can be changed after that.
    /// </summary>
    public sealed class ChronoSettings : IUpgradableSettings, IScaledWidgetSettings
    {
        private const int CurrentVersion = 2;

        public const int MinScale = 25;
        public const int MaxScale = 400;
        public const string DefaultColor = "#FFFFFF";
        public const string DefaultFillColor = "#101010";

        /// <summary>0 for a file from before styles had colours of their own, 1 from before Arc, Graph and Measure were redrawn.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = "Square";
        public string Background { get; set; } = WidgetBackgrounds.None;
        public string TextColor { get; set; } = DefaultColor;
        public string AccentColor { get; set; } = DefaultColor;

        /// <summary>Uses the desktop's accent instead of <see cref="AccentColor"/>.</summary>
        public bool UseSystemAccent { get; set; }

        /// <summary>The empty part of Measure's pill.</summary>
        public string FillColor { get; set; } = DefaultFillColor;

        public bool Shadow { get; set; } = true;

        /// <summary>False lays a style that <see cref="ChronoPreset.Turns"/> on its side.</summary>
        public bool Upright { get; set; } = true;

        /// <summary>The size of the clock in percent; dragging the widget's edge sets it. No style changes it.</summary>
        public int Scale { get; set; } = 100;

        public bool TwentyFourHour { get; set; } = true;
        public bool ShowSeconds { get; set; } = true;
        public bool ShowDate { get; set; } = true;

        /// <summary>Puts Smart's date above the time instead of below it.</summary>
        public bool DateAbove { get; set; }

        /// <summary>One of <see cref="ChronoRings"/>, for Arc.</summary>
        public string RingAround { get; set; } = ChronoRings.Clock;

        /// <summary>One of <see cref="ChronoDigits"/>, for Graph.</summary>
        public string Digits { get; set; } = ChronoDigits.None;

        /// <summary>False moves the moving parts once a second.</summary>
        public bool SmoothMotion { get; set; } = true;

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            if (Style == "16")
            {
                (Style, DateAbove, old) = ("Smart", true, true);
            }

            ChronoPreset preset = ChronoPreset.For(Style);
            // A style Chrono no longer has leaves its colours behind too.
            if (Version < 1 || !preset.Id.Equals(Style, StringComparison.OrdinalIgnoreCase))
            {
                preset.ApplyTo(this);
                old = true;
            }
            else if (Version == 1 && preset.Id == "Measure")
            {
                // The water took the digits' colour, and the second colour was the pill's.
                (FillColor, AccentColor) = (AccentColor, TextColor);
            }

            if (Version < CurrentVersion)
            {
                // Before they were redrawn, Arc's ring was over the date and Graph had its digits on the hands.
                RingAround = preset.Id == "Arc" ? ChronoRings.Date : RingAround;
                Digits = preset.Id == "Graph" ? ChronoDigits.Inside : Digits;
            }

            Version = CurrentVersion;
            Style = preset.Id;
            Scale = Math.Clamp(Scale, MinScale, MaxScale);
            return old;
        }
    }

    public sealed class CanvasSettings : IUpgradableSettings, ICardSettings, IWidgetSettings
    {
        private const int CurrentVersion = 1;

        /// <summary>0 for a file from before Trend, Text and Plain.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = CanvasLook.Trend;
        public string Background { get; set; } = WidgetBackgrounds.Native;
        public int Scale { get; set; } = 100;
        public int Corner { get; set; } = 20;

        /// <summary>Only the figures: one line of them, or Plain's bars.</summary>
        public bool Compact { get; set; }

        /// <summary>How far back Trend looks; one of <see cref="CanvasFigures.Spans"/>.</summary>
        public int Minutes { get; set; } = 1;

        /// <summary>Plain's text against its right side.</summary>
        public bool AlignRight { get; set; }

        public bool ShowCpu { get; set; } = true;
        public bool ShowRam { get; set; } = true;
        public bool ShowDisk { get; set; } = true;
        public bool ShowHost { get; set; } = true;

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            if (old || Style is not (CanvasLook.Trend or CanvasLook.Text or CanvasLook.Plain))
            {
                CanvasLook.Replace(this);
                old = true;
            }

            Minutes = CanvasFigures.Spans.Contains(Minutes) ? Minutes : 1;
            Version = CurrentVersion;
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            return old;
        }
    }

    public sealed class PhonoSettings : IUpgradableSettings, ICardSettings, IWidgetSettings
    {
        private const int CurrentVersion = 1;

        public const int DefaultCorner = 16;

        /// <summary>0 for a file from before Compact and Square were redrawn and took the other styles' place.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = PhonoLook.Compact;
        public string Background { get; set; } = WidgetBackgrounds.Native;

        /// <summary>The size of the widget in percent; dragging its edge sets it. No style changes it.</summary>
        public int Scale { get; set; } = 100;

        /// <summary>How round the widget's corners are, in pixels at full size.</summary>
        public int Corner { get; set; } = DefaultCorner;

        public bool RoundCover { get; set; }

        /// <summary>Takes the colours of the card and its controls from the cover.</summary>
        public bool CoverColors { get; set; }

        public bool ShowArtist { get; set; } = true;
        public bool ShowProgress { get; set; } = true;

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            if (old || Style is not (PhonoLook.Compact or PhonoLook.Square))
            {
                PhonoLook.Replace(this);
                old = true;
            }

            Version = CurrentVersion;
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            return old;
        }
    }

    /// <summary>
    /// Pulse's look and sound response. Choosing a style fills most of these in (<see cref="PulsePreset"/>); each can be
    /// changed after that.
    /// </summary>
    public sealed class PulseSettings : IUpgradableSettings, IScaledWidgetSettings
    {
        private const int CurrentVersion = 2;

        public const int MinBands = 8;
        public const int MaxBands = 240;
        public const int MaxHeight = 600;
        public const int MinBarWidth = 2;
        public const int MaxBarWidth = 60;
        public const int MaxGap = 30;
        public const int MaxRounding = 30;
        public const int MaxCorner = 100;
        public const int MinRadius = 20;
        public const int MaxRadius = 300;
        public const int MinWaveWidth = 300;
        public const int MaxWaveWidth = 1920;
        public const int MaxFallMs = 1000;
        public const int MaxSmoothing = 10;
        public const int MinScale = 5;
        public const int MaxScale = 400;
        public const string DefaultFirstColor = "#3FA9F5";
        public const string DefaultLastColor = "#B04CFF";

        /// <summary>0 for a file from before styles filled in the other settings, 1 from before Smooth, Screen and Boxes were redrawn.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = "Regular";
        public string Background { get; set; } = WidgetBackgrounds.None;

        /// <summary>One of <see cref="PulseShapes"/>.</summary>
        public string VisualizerType { get; set; } = PulseShapes.Bar;

        /// <summary>One of <see cref="PulsePalettes"/>.</summary>
        public string Palette { get; set; } = PulsePalettes.White;

        /// <summary>The colours of the first and last bar with <see cref="PulsePalettes.Custom"/>, as <c>#RRGGBB</c>.</summary>
        public string FirstColor { get; set; } = DefaultFirstColor;

        public string LastColor { get; set; } = DefaultLastColor;

        public bool FadeWithLoudness { get; set; }
        public int Bands { get; set; }
        public int Height { get; set; }
        public int BarWidth { get; set; }
        public int Gap { get; set; }
        public int Rounding { get; set; }

        /// <summary>One of <see cref="PulseCorners"/>.</summary>
        public string Corners { get; set; } = PulseCorners.Same;

        /// <summary>How round each corner of the whole mosaic is, in percent; 100 for all four makes a circle or an oval.</summary>
        public int CornerTopLeft { get; set; }

        public int CornerTopRight { get; set; }
        public int CornerBottomRight { get; set; }
        public int CornerBottomLeft { get; set; }

        /// <summary>One of <see cref="PulseMirrors"/>.</summary>
        public string Mirror { get; set; } = PulseMirrors.None;

        public int Radius { get; set; }
        public int WaveWidth { get; set; } = 1200;

        /// <summary>The size of the whole drawing in percent; dragging the widget's edge sets it. No style changes it.</summary>
        public int Scale { get; set; } = 100;

        /// <summary>From 0 to 100; 50 leaves the sound as it is.</summary>
        public int Sensitivity { get; set; } = 50;

        public int FallMs { get; set; }
        public int Smoothing { get; set; }
        public bool OnlyWhilePlaying { get; set; }

        /// <summary>Gives all four corners the same roundness, unless they are set one by one.</summary>
        public void RoundCornersAlike(int roundness)
        {
            if (Corners == PulseCorners.Same)
            {
                (CornerTopLeft, CornerTopRight, CornerBottomRight, CornerBottomLeft) = (roundness, roundness, roundness, roundness);
            }
        }

        /// <summary>Whether the widget and its background are gone while there is no sound.</summary>
        public bool HideInSilence { get; set; }

        /// <summary>
        /// Gives a file from before version 1 the whole look of its style, and keeps numbers edited by hand within
        /// what the settings page offers.
        /// </summary>
        public bool Upgrade()
        {
            PulsePreset preset = PulsePreset.For(Style);
            PulsePreset? dropped = PulsePreset.Dropped.FirstOrDefault(p => p.Id.Equals(Style, StringComparison.OrdinalIgnoreCase));
            bool known = dropped is not null || preset.Id.Equals(Style, StringComparison.OrdinalIgnoreCase);
            bool old = Version < CurrentVersion || preset.Id != Style;
            if (Version < 1 || !known)
            {
                bool wasRound = VisualizerType.Equals(PulseShapes.Round, StringComparison.OrdinalIgnoreCase);
                (dropped ?? preset).ApplyTo(this);
                VisualizerType = wasRound ? PulseShapes.Round : VisualizerType;
            }
            else if (Version == 1 && preset.Id is "Smooth" or "Screen" or "Boxes")
            {
                // Sizes chosen for the old drawing do not suit the new one.
                preset.ApplyTo(this);
            }

            // Some styles are one shape and no other, and only they draw it.
            if (preset.IsItsShape)
            {
                old |= VisualizerType != preset.Shape;
                VisualizerType = preset.Shape;
            }
            else if (PulsePreset.All.FirstOrDefault(p => p.IsItsShape && p.Shape == VisualizerType) is { } drawn)
            {
                preset = drawn;
                old = true;
            }

            // What a dropped style looked like is all in the other settings, which Regular draws the same.
            Style = preset.Id;
            Version = CurrentVersion;
            Bands = Math.Clamp(Bands, MinBands, MaxBands);
            Height = Math.Clamp(Height, 0, MaxHeight);
            BarWidth = Math.Clamp(BarWidth, MinBarWidth, MaxBarWidth);
            Gap = Math.Clamp(Gap, 0, MaxGap);
            Rounding = Math.Clamp(Rounding, 0, MaxRounding);
            CornerTopLeft = Math.Clamp(CornerTopLeft, 0, MaxCorner);
            CornerTopRight = Math.Clamp(CornerTopRight, 0, MaxCorner);
            CornerBottomRight = Math.Clamp(CornerBottomRight, 0, MaxCorner);
            CornerBottomLeft = Math.Clamp(CornerBottomLeft, 0, MaxCorner);
            if (Corners != PulseCorners.Each)
            {
                bool alike = CornerTopRight == CornerTopLeft && CornerBottomRight == CornerTopLeft && CornerBottomLeft == CornerTopLeft;
                Corners = alike ? PulseCorners.Same : PulseCorners.Each;
            }

            Radius = Math.Clamp(Radius, MinRadius, MaxRadius);
            WaveWidth = Math.Clamp(WaveWidth, MinWaveWidth, MaxWaveWidth);
            Scale = Math.Clamp(Scale, MinScale, MaxScale);
            Sensitivity = Math.Clamp(Sensitivity, 0, 100);
            FallMs = Math.Clamp(FallMs, 0, MaxFallMs);
            Smoothing = Math.Clamp(Smoothing, 0, MaxSmoothing);
            return old;
        }
    }

    /// <summary>Settings that bring themselves up to date when they are loaded.</summary>
    public interface IUpgradableSettings
    {
        /// <summary>True when the file should be saved again.</summary>
        bool Upgrade();
    }

    public sealed class TesseraSettings : IUpgradableSettings
    {
        private const int CurrentVersion = 1;

        /// <summary>0 in a file from before Fluent and Meter had settings in place of near copies.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = "Fluent";

        /// <summary>For Fluent: one of <see cref="TesseraVolumePlaces"/>.</summary>
        public string VolumePlace { get; set; } = TesseraVolumePlaces.Beside;

        /// <summary>For Fluent: the volume and the player are two cards with a gap.</summary>
        public bool SplitPanels { get; set; }

        /// <summary>For Fluent: the track's progress bar and times.</summary>
        public bool ShowProgress { get; set; } = true;

        /// <summary>For Fluent: one of <see cref="TesseraArtworkPlaces"/>.</summary>
        public string ArtworkPlace { get; set; } = TesseraArtworkPlaces.Left;

        /// <summary>For Meter: one of <see cref="TesseraBarShapes"/>.</summary>
        public string BarShape { get; set; } = TesseraBarShapes.Pill;

        /// <summary>Nine-point anchor: TL/TC/TR/CL/CC/CR/BL/BC/BR.</summary>
        public string Position { get; set; } = "CR";
        public int MonitorIndex { get; set; } = 1;
        public int XPad { get; set; } = 20;
        public int YPad { get; set; } = 20;
        public int AutoDismissMs { get; set; } = 2000;
        /// <summary>0 = fade, 1 = fast slide+fade, 2 = fancy slide+fade</summary>
        public int Ani { get; set; } = TesseraFlyoutAnimationPolicy.DefaultAni;
        /// <summary>The side the flyout slides in from: Left/Right/Top/Bottom. By default the edge <see cref="Position"/> is at.</summary>
        public string AniDir { get; set; } = "Right";
        /// <summary>Linear, InCubic, OutCubic, InOutCubic, InQuart, OutQuart, InOutQuart (YourFlyouts Easetype).</summary>
        public string AniEase { get; set; } = TesseraFlyoutAnimationPolicy.DefaultEase;
        /// <summary>YourFlyouts AniSteps (10..40).</summary>
        public int AniSteps { get; set; } = TesseraFlyoutAnimationPolicy.DefaultAniSteps;
        /// <summary>YourFlyouts AnimationDisplacement in physical pixels (10..200).</summary>
        public int AnimationDisplacement { get; set; } = TesseraFlyoutAnimationPolicy.DefaultDisplacementPx;
        /// <summary>Default on: Win11 volume notifications are often unreliable (JaxCore guidance).</summary>
        public bool UseLegacyVolumeHooks { get; set; } = true;
        public double LegacyVolumeStep { get; set; } = 0.02;
        public bool EnableMediaFlyouts { get; set; } = true;
        public bool EnableLockFlyouts { get; set; } = true;
        public bool EnableFlightFlyouts { get; set; } = true;
        public bool ShowMediaStripOnVolume { get; set; } = true;
        /// <summary>Soft frost tint on flyout shell (not native translucency).</summary>
        public bool UseAcrylicBackdrop { get; set; } = true;
        /// <summary>
        /// The OS blur behind eligible Tessera flyouts (Windows AcrylicBlur, KWin's blur). Honored only after the
        /// platform's eval sign-off; default on, and drawn as Frosted where the system has no blur.
        /// </summary>
        public bool UseNativeTranslucency { get; set; } = true;

        /// <summary>
        /// Legacy JSON key from before the Native Translucency rename: read into <see cref="UseNativeTranslucency"/>,
        /// never written, so a saved file holds one key and the two cannot disagree.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public bool? UseOsAcrylic
        {
            get => null;
            set
            {
                if (value is bool legacy)
                {
                    UseNativeTranslucency = legacy;
                }
            }
        }
        /// <summary>Subtle click-through desktop dim behind flyout.</summary>
        public bool UseFocusDim { get; set; } = true;
        /// <summary>Flyout size multiplier percent (50-150). Default 100.</summary>
        public int FlyoutScalePercent { get; set; } = 100;
        /// <summary>Skia live backdrop blur on Tessera glass.</summary>
        public bool UseBackdropBlur { get; set; } = true;

        /// <summary>Legacy JSON key; mirrors <see cref="UseBackdropBlur"/>.</summary>
        public bool UseBakedFrost
        {
            get => UseBackdropBlur;
            set => UseBackdropBlur = value;
        }
        /// <summary>Custom flyout accent (#RRGGBB). Empty = Windows system accent.</summary>
        public string AccentColor { get; set; } = "";

        /// <summary>Gives a file that names a dropped style the one that replaced it.</summary>
        public bool Upgrade()
        {
            string saved = Style;
            bool old = Version < CurrentVersion;
            Version = CurrentVersion;
            TesseraLook.Replace(this);
            return old || Style != saved;
        }
    }

    public sealed class MixdeckSettings : IUpgradableSettings, ICardSettings, IWidgetSettings
    {
        public const int DefaultCorner = 20;
        private const int CurrentVersion = 1;

        /// <summary>0 for a file from before Faders and Lines.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = MixdeckLook.Faders;
        public string Background { get; set; } = WidgetBackgrounds.Native;
        public int Scale { get; set; } = 100;
        public int Corner { get; set; } = DefaultCorner;

        /// <summary>Dark text on a light card.</summary>
        public bool Light { get; set; }

        /// <summary>The apps' icons as they are, instead of in one colour.</summary>
        public bool ColourIcons { get; set; } = true;

        /// <summary>The palette of a file from before version 1; read once.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ColorScheme { get; set; }

        public string HotkeyGesture { get; set; } = "Ctrl+Alt+X";
        public bool CloseOnEscape { get; set; } = true;

        /// <summary>Stays open while other windows are used.</summary>
        public bool Pinned { get; set; }

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            if (old || !MixdeckLook.IsKnown(Style))
            {
                MixdeckLook.Replace(this);
                old = true;
            }

            Version = CurrentVersion;
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            return old;
        }
    }

    public sealed class InlaySettings : IUpgradableSettings, ICardSettings, IWidgetSettings
    {
        private const int CurrentVersion = 1;

        /// <summary>The shortcut of a file from before the palette, which moves to the new default.</summary>
        private const string OldShortcut = "Ctrl+Alt+I";

        /// <summary>Windows changes the keyboard language with Win+Space, so there it is only taken when chosen. Command Palette has Win+Alt+Space.</summary>
        public static string DefaultShortcut => OperatingSystem.IsWindows() ? "Ctrl+Alt+Space" : "Win+Space";

        /// <summary>0 for a file from before the palette.</summary>
        public int Version { get; set; }

        public string Background { get; set; } = WidgetBackgrounds.Native;

        /// <summary>Dark text on a light card.</summary>
        public bool Light { get; set; }
        public int Scale { get; set; } = 100;
        public int Corner { get; set; } = 20;

        /// <summary>How much of the accent colour runs through the card, from 0 to 100.</summary>
        public int AccentTint { get; set; }

        /// <summary>Only the search field until something is typed.</summary>
        public bool StartSmall { get; set; }
        public string HotkeyGesture { get; set; } = DefaultShortcut;

        /// <summary>Opens on the main screen instead of the one in use.</summary>
        public bool OnMainScreen { get; set; }

        /// <summary>Leaves the shortcut to an app that fills the screen.</summary>
        public bool SkipFullScreen { get; set; }
        public bool CloseOnEscape { get; set; } = true;

        /// <summary>Esc empties the search first, and closes the next time.</summary>
        public bool EscClearsFirst { get; set; }

        /// <summary>How long the search is kept after closing.</summary>
        public int KeepSearchSeconds { get; set; }

        /// <summary>Puts what is used most first, which means keeping count of it.</summary>
        public bool LearnsUse { get; set; } = true;

        /// <summary>One of <see cref="WebSearch.Names"/>.</summary>
        public string SearchEngine { get; set; } = WebSearch.DuckDuckGo;
        public List<string> Pins { get; set; } = OperatingSystem.IsWindows() ? ["notepad", "calc"] : [];

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            if (old)
            {
                HotkeyGesture = HotkeyGesture.Equals(OldShortcut, StringComparison.OrdinalIgnoreCase) ? DefaultShortcut : HotkeyGesture;
                // Earlier versions pinned Windows' own apps everywhere.
                _ = OperatingSystem.IsWindows() ? 0 : Pins.RemoveAll(LaunchTargetCatalog.IsWindowsOnly);
            }

            Version = CurrentVersion;
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            AccentTint = Math.Clamp(AccentTint, 0, 100);
            return old;
        }
    }

    public sealed class ChordSettings : IUpgradableSettings, ICardSettings, IWidgetSettings
    {
        private const int CurrentVersion = 1;

        /// <summary>0 for a file from before the grid of tiles.</summary>
        public int Version { get; set; }

        /// <summary>One of <see cref="ChordLook"/>.</summary>
        public string Style { get; set; } = ChordLook.Grid;
        public string Background { get; set; } = WidgetBackgrounds.Native;
        public int Scale { get; set; } = 100;
        public int Corner { get; set; } = 20;
        public string HotkeyGesture { get; set; } = "Ctrl+Alt+K";

        /// <summary>One of <see cref="ChordNotices"/>, for an action opened with its own shortcut.</summary>
        public string Notice { get; set; } = ChordNotices.Bottom;
        public bool CloseOnEscape { get; set; } = true;
        public List<ChordAction> Actions { get; set; } =
        [
            new() { Name = "Notepad", Target = "notepad" },
            new() { Name = "Calculator", Target = "calc" },
            new() { Name = "Settings", Target = "ms-settings:" }
        ];

        public bool Upgrade()
        {
            bool old = Version < CurrentVersion;
            // Bottom was the one older style with a row at the bottom.
            Style = Style is "Bottom" or ChordLook.Dock ? ChordLook.Dock : ChordLook.Grid;
            Version = CurrentVersion;
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            return old;
        }
    }

    public sealed class ChordAction
    {
        public string Name { get; set; } = "";
        public string Target { get; set; } = "";

        /// <summary>Opens it from anywhere, for example <c>Ctrl+Alt+B</c>; empty for none.</summary>
        public string Shortcut { get; set; } = "";
    }

    public sealed class SubstrateSettings : IUpgradableSettings, ICardSettings
    {
        /// <summary>Dark text on light cards.</summary>
        public bool Light { get; set; }

        /// <summary>Blurs the desktop behind the cards, besides dimming it.</summary>
        public bool BlurDesktop { get; set; } = true;
        public int Scale { get; set; } = 100;
        public int Corner { get; set; } = 18;
        public string HotkeyGesture { get; set; } = "Ctrl+Alt+Q";
        public bool ShowMute { get; set; } = true;
        public bool CloseOnEscape { get; set; } = true;

        public bool Upgrade()
        {
            Scale = Math.Clamp(Scale, WidgetScale.CardMin, WidgetScale.CardMax);
            Corner = Math.Clamp(Corner, 0, WidgetScale.CardMaxCorner);
            return false;
        }
    }

    public sealed class SlateSettings : IUpgradableSettings
    {
        public const string DefaultTextColor = "#FFFFFF";
        public const int MinClockSize = 30;
        public const int MaxClockSize = 130;
        private const int CurrentVersion = 1;

        /// <summary>0 in a file from before Slate covered the screen, which named a style and no look.</summary>
        public int Version { get; set; }

        public string Style { get; set; } = SlateStyles.Base;

        /// <summary>What each line of text says (<see cref="SlateLines"/>).</summary>
        public string FirstLine { get; set; } = SlateLines.Date;
        public string SecondLine { get; set; } = SlateLines.None;
        public bool TwentyFourHour { get; set; } = true;

        /// <summary>How Base shows its clock: <see cref="SlateClockLayouts"/>, <see cref="SlateClockWeights"/>, a size in percent and <see cref="SlateClockPlaces"/>.</summary>
        public string ClockLayout { get; set; } = SlateClockLayouts.Stacked;
        public string ClockWeight { get; set; } = SlateClockWeights.Mixed;
        public int ClockSize { get; set; } = 100;
        public string ClockPlace { get; set; } = SlateClockPlaces.Centre;

        public string TextColor { get; set; } = DefaultTextColor;
        public string AccentColor { get; set; } = DefaultTextColor;
        public string BackgroundColor { get; set; } = "#121212";

        /// <summary>How much of the desktop the background hides, in percent.</summary>
        public int BackgroundStrength { get; set; } = 78;
        public bool BlurDesktop { get; set; } = true;

        /// <summary>The path of the user's picture, or empty.</summary>
        public string Picture { get; set; } = "";

        /// <summary>Which screen shows the clock (<see cref="SlateScreens"/>).</summary>
        public string ClockOn { get; set; } = SlateScreens.Main;

        public int IdleSeconds { get; set; } = 300;
        public bool HideOnFullscreen { get; set; } = true;
        public bool NotWhileMediaPlays { get; set; }

        /// <summary>True when Slate should not show by itself; its shortcut still shows it.</summary>
        public bool Paused { get; set; }

        /// <summary>Shortcuts, empty for none.</summary>
        public string PauseGesture { get; set; } = "";
        public string ShowNowGesture { get; set; } = "";

        /// <summary>Gives a file from before version 1 the look of its style, and drops styles Slate does not have.</summary>
        public bool Upgrade()
        {
            string saved = Style;
            bool old = Version < CurrentVersion;
            if (old)
            {
                SlatePreset.For(Style == SlateStyles.LegacyPicture ? SlateStyles.Picture : Style).ApplyTo(this);
                AccentColor = saved == SlateStyles.DroppedNinety ? "#F23400" : AccentColor;
                Version = CurrentVersion;
            }

            if (saved == SlateStyles.DroppedNinety)
            {
                (ClockLayout, ClockWeight) = (SlateClockLayouts.OneLine, SlateClockWeights.Bold);
            }

            Style = SlatePreset.For(Style).Style;
            old |= Style != saved;
            ClockSize = Math.Clamp(ClockSize, MinClockSize, MaxClockSize);
            BackgroundStrength = Math.Clamp(BackgroundStrength, 0, 100);
            return old;
        }
    }

    public sealed class HubSettings
    {
        /// <summary>When true, a start at sign-in leaves the Hub window closed.</summary>
        public bool StartInTray { get; set; }

        /// <summary>
        /// When true, each start asks GitHub once whether there is a newer release (<see cref="Update.StartupUpdateCheckPolicy"/>).
        /// </summary>
        public bool CheckForUpdatesAtStart { get; set; } = true;

        /// <summary>When true, window close hides to tray; when false, close exits the host.</summary>
        public bool CloseMinimizesToTray { get; set; } = true;

        /// <summary>
        /// When true, the OS reduce-motion setting turns flyout slides into fades (<see cref="HostPlatform.ReducedMotionPolicy"/>).
        /// Off by default: many people turn Windows animations off for speed, and the flyout look is their own choice.
        /// </summary>
        public bool FollowSystemReducedMotion { get; set; }

        /// <summary>Whether the Host has offered the default modules (<see cref="Install.DefaultModulesPolicy"/>).</summary>
        public bool DefaultModulesOffered { get; set; }
    }
}
