# Parity checklist

Living flags live in `host/MosaicShell.Core.Tests/HubParityBacklogTests.cs`. Full flag-naming conventions and current true/false status: [`.github/docs/parity.md`](../../.github/docs/parity.md). This page is the detailed per-module bar each `_mvp` flag must meet.

**Convention:** `*_skeleton` = wiring exists (arm/hotkey/stub UI). `*_mvp` = JaxCore-comparable user-visible slice (see bars below). Do not mark `_mvp` true without the bar met.

**B5:** Rainmeter hub / skin trees are gone from the repo. Runtime is Host-only; `Tiles/{Id}` are native install stubs. Legacy promises: [`docs/legacy/`](../legacy/).

## Tessera

Runtime is host-only; `Tiles/Tessera` is a native install stub. B0 is **not** full YourFlyouts parity.

| Flag                                     | Meaning                                                                                                                                                                                                                                                                                |
| ---------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `tessera_osd_flyout`                     | Armed flyout + OSD suppress (+ ShellHook triggers)                                                                                                                                                                                                                                     |
| `tessera_named_styles`                   | Style catalog JaxCore ids                                                                                                                                                                                                                                                              |
| `tessera_locks_flight`                   | Lock-key + airplane flyouts                                                                                                                                                                                                                                                            |
| `tessera_live_update_multimonitor`       | Reuse/update window; monitor + anchor math                                                                                                                                                                                                                                             |
| `tessera_fluent_win11_kit`               | Fluent arranged by settings, Win11 look                                                                                                                                                                                                                                                |
| `tessera_layout_fidelity`                | **true**: all seven StyleCatalog styles signed off; proofs in [`.github/res/Tessera/`](../../.github/res/Tessera/)                                                                                                                                                                     |
| `tessera_native_translucency_win11_eval` | **true**: Win11 native translucency trial (single-shell + H3 stacked N-window); hub toggle or `--tessera-native-translucency`; the default for new installs, with frost where the system has no blur. See [tessera-native-translucency-spike.md](tessera-native-translucency-spike.md) |
| `tessera_fluent_yourflyouts`             | **true**: Fluent / Win11 / Center tightened for Host identity (compact, soft frost, optional baked wash)                                                                                                                                                                               |
| `tessera_media_smtc_only`                | **false**: SMTC is not the only media path                                                                                                                                                                                                                                             |
| `tessera_media_browser`                  | **true**: browser players read by the Grout extension (title, artist, cover, like and dislike); UI Automation reads YouTube Music like and dislike without it                                                                                                                          |
| `tile_tessera_mvp`                       | Armed flyouts + named styles (Host path)                                                                                                                                                                                                                                               |

References: [YourFlyouts](https://github.com/Jax-Core/YourFlyouts) (visual), [ModernFlyouts](https://github.com/ModernFlyouts-Community/ModernFlyouts) (OSD / ShellHook).

### Known gaps vs YourFlyouts

- Soft frost / focus dim are **Host identity** (Avalonia tint); optional Skia baked frost wash (MagickMeter-style, opt-in)
- Full color/size DLC beyond Host settings pages
- Brightness / airplane caveats on some Win11 builds (see YourFlyouts README)
- Vendor laptop OEM HUDs unsupported
- Rainmeter-style multi-player Auto NowPlaying (sources are SMTC and the Grout extension)

Screenshot proof checklist and process: [`screenshots/README.md`](screenshots/README.md).

## Mixdeck MVP bar (must all hold for `tile_mixdeck_mvp`)

- Overlay: per-app sessions from `IAppAudioService`
- Mute toggle + volume slider per session
- StyleCatalog style reflected in chrome
- Hotkey / Pixel deep-link opens **overlay**, not placeholder flyout text

## Widget MVP bars (B2)

`Tiles/{Chrono,Phono,Pulse,Canvas}` are native install stubs. Runtime is `TileRuntime` and the views in `host/MosaicShell.Host/Tiles/Surfaces` only. Full StyleCatalog pixel skins remain later (`layout_fidelity`-style flags if added).

### Chrono (`tile_chrono_mvp`)

- Live clock + date from system time
- `TwentyFourHour` / `ShowSeconds` / `ShowDate` from `ChronoSettings`
- A style is a preset (`ChronoPreset`) with a clock of its own; its colours can be changed after that
- Turning it on in the Hub opens the overlay via TileRuntime

### Phono (`tile_phono_mvp`)

- Title / artist (and thumbnail when present) from the shared media service
- Working prev / play-pause / next via `IMediaSessionService`
- Two styles, Compact and Square; an older saved style opens as the closest of them
- Media comes from the same service as Tessera: SMTC, plus the Grout extension for browser players

### Pulse (`tile_pulse_mvp`)

- Bars, circle or waves driven by the frequency spectrum of `IAudioLevelService`, not RNG
- A style is a preset (`PulsePreset`) that fills in `PulseSettings`; each setting can be changed after that
- Turning it on in the Hub opens the overlay via TileRuntime

### Canvas (`tile_canvas_mvp`)

- Live CPU / RAM / disk / host from `ISystemMetricsService`
- Section toggles from `CanvasSettings`
- Three styles, Trend, Text and Plain, with Compact as a setting; an older saved style opens as Trend
- Trend looks back 1, 5, 15, 30 or 60 minutes; the readings start when the widget does
- The window fits the sections that are on
- Turning it on in the Hub opens the overlay via TileRuntime

## Desktop widget chrome

Every widget has the same background choice, `WidgetBackgrounds`: None, Solid, Frosted or Native Translucency, drawn with the
values of Tessera's flyouts (`WidgetBackgroundPolicy`, `GlassFinish`). A third-party widget gets Solid.

Legacy Chrono/Phono/Pulse/Canvas had **no product title strip**; content filled the skin. Shared right-click Ctx offered Configure, Align, Z layer, Refresh, Unload.

Native overlays must match that shape:

| Feature                                              | Status                                          |
| ---------------------------------------------------- | ----------------------------------------------- |
| Single chrome frame (no nested module title)         | **required**: content fills `TileOverlayWindow` |
| Whole-surface drag                                   | **required** (skip interactive controls)        |
| Right-click: Configure in Hub                        | **required**                                    |
| Right-click: Align (center / corners)                | **required**                                    |
| Right-click: Lock in place (no drag, resize, align)  | **required**                                    |
| Right-click: Z layer (desktop / normal / top)        | **required**                                    |
| Right-click: Refresh / Unload                        | **required**                                    |
| Widgets default desktop Z (Pulse was AlwaysOnTop=-2) | **required**                                    |
| Position persist                                     | SessionStore                                    |
| Style-driven layout fidelity                         | later (`layout_fidelity`)                       |
| Phono AutoHide when idle                             | later                                           |
| Canvas DynamicWindowSize / section toggles           | **required**                                    |

## Hotkey capability MVP bars (B3, must all hold for `tile_*_mvp`)

Armed hotkey opens a **Host overlay** via bridge (same pattern as Mixdeck), not a placeholder flyout.

### Inlay (`tile_inlay_mvp`)

- Hotkey opens Host overlay via bridge
- Pins from `InlaySettings` render and launch (`AppLauncher`)
- Typing ranks apps, settings pages, tiles, controls and commands in one list; Enter runs the highlighted one's first action,
  and Ctrl+K lists the others
- One style, `Base`; an older saved style is dropped, and an old default shortcut becomes the new one
- What could lose work asks first, with Cancel highlighted
- Escape closes the actions menu or the question first, then the overlay

### Chord (`tile_chord_mvp`)

- Hotkey opens Host overlay via bridge
- `ChordSettings.Actions` shown as tiles; typing lights up the best match, the arrow keys move, and Enter opens it and
  closes the overlay (fallback: raw text as path/URI)
- An app that is open is shown (`IRunningApps`), also by an action's own shortcut; Ctrl+N starts another window
- Styles: `Grid` in the middle of the screen and `Dock` as one row at the bottom; an older saved Bottom becomes Dock
- Using another window closes it (`OverlayDismissal`, shared by every overlay; not the Hub, its own menu or a drag). The
  dismiss button under it hides while the pointer is on the overlay, and dims its Esc key while the overlay is without the focus. Mixdeck can be pinned
- An action with a `Shortcut` opens without the overlay and leaves a notice (`ChordSettings.Notice`); a failure is always said
- Escape closes overlay

### Substrate (`tile_substrate_mvp`)

- Hotkey opens Host overlay via bridge
- Mute and the volume bar wired to `IAudioService`; the brightness bar when `IBrightnessService.IsSupported`
- The player is Tessera's (`TesseraPlayer`) and follows `IMediaSessionService`; Mixer, Apps and Slate open those modules when they are installed
- `ShowMute` hides mute tile when false
- One design over the dimmed screen; Escape or a click beside the cards closes

## Slate MVP bar (B4, must hold for `tile_slate_mvp`)

- Arm starts idle watch with `SlateSettings.IdleSeconds` (clamped to at least 30 s)
- Idle opens Host overlay via bridge (not tiny flyout); live clock updates
- When `HideOnFullscreen` is true, suppress idle show if fullscreen probe reports fullscreen
- Disarm stops idle and hides overlay

## Skeleton vs MVP (other tiles)

| Skeleton                                  | MVP                                  |
| ----------------------------------------- | ------------------------------------ |
| `tile_mixdeck_skeleton`                   | `tile_mixdeck_mvp`                   |
| `tile_chrono/phono/pulse/canvas_skeleton` | corresponding `_mvp` (bars above)    |
| `tile_inlay/chord/substrate_skeleton`     | corresponding `_mvp` (B3 bars above) |
| `tile_slate_skeleton`                     | `tile_slate_mvp` (B4 bar above)      |

## Companion proofs

True flags map to named tests in `HubParityBacklogTests.CompanionProof` (e.g. `Armed_tessera_shows_flyout_on_volume_change`).

## Supersession waves

See [architecture.md](../architecture.md#roadmap). B5 (Host-only repo) is complete.
