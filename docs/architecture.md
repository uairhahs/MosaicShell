# Architecture

MosaicShell is a **tray host process** written with Avalonia and Windows APIs only: no Rainmeter bridge, no `.ini` interpreter. It runs armed capabilities (background HUD/OSD behaviors) and widget overlays (desktop tiles) in one process. It is not a separate Windows service today: everything runs in-process with shared platform services owned by `CapabilityDaemon`.

This page supersedes `docs/native-rewrite.md` and `docs/architecture-native.md`; both are now folded in here.

## Process layers

```text
MosaicShell.Host (tray, Avalonia UI thread)
  CapabilityDaemon          arm/disarm, persist, shared platform
    CapabilityFlyoutPlatform  Present/Patch/SoftRefresh, dismiss suppress
    MediaSessionPlatform      SMTC signal classification
  HostServices                OS adapters (audio, SMTC, shell hook, locks, and more)
  IModuleCapability            per-module: settings + build FlyoutRequest + hooks
  IFlyoutPresenter (Host)      Avalonia windows, coalesced patch queue
```

`CapabilityDaemon` is the lifecycle coordinator, not the whole host; do not conflate the two. The daemon owns platform services, and modules only ever see them through `ICapabilityContext`.

### Entry points

| Process                            | Role                                          |
| ---------------------------------- | --------------------------------------------- |
| `MosaicShell.Host.exe`             | Full Hub + tray + flyout IPC server (default) |
| `MosaicShell.Host.exe --tray-only` | Tray + capabilities; Hub hidden until opened  |
| `MosaicShell.Worker.exe`           | Headless daemon; flyouts via IPC to Host      |

`CapabilityStore` persists a **list** of armed module ids; one daemon runs Tessera, Mixdeck, Slate, and any other armed capabilities together, and that's the normal mode. Whichever process starts first owns the daemon; a Host that starts second controls the Worker's daemon over IPC instead. Worker also needs Host's flyout IPC server and keeps retrying for 2 minutes, so start Host within that time after Worker. Worker has no browser media sources (Grout), so its media flyouts carry SMTC data only.

## Dependency hierarchy

```text
Tiles/{Id}/                 install stubs only (module.native.json + README)
        |
        v
MosaicShell.Core            catalogs, *Spec / *Policy, services, capabilities, settings
        ^
        |  ProjectReference only this way
        |
MosaicShell.Core.Tests      asserts Core; Hub parity honesty gates
MosaicShell.Host             Avalonia hub, flyouts, tile surfaces (reads Core)
```

**Hard rules:**

1. **Core never references Avalonia or Host.** Pure .NET + Windows service adapters, UI-agnostic.
2. **Host never invents a second source of truth** for alphas, sizes, hex, glass modes, glyph ids, or composition hints: those live in Core `*Spec` / `*Policy` / `*Catalog` / `HostPlatform/*Policy` types. A Host binder reads the contract; it does not restate the literal.
3. **`Tiles/{Id}/` is not the runtime.** Runtime lives under `host/`. The stub exists only so install / `ModuleCatalog.IsInstalled` works.

Every behavior change that affects chrome, policy, parity, or capability shape is expected to follow this repo's TDD loop: add/extend a Core contract, write a failing test in `MosaicShell.Core.Tests`, confirm red, implement the minimal Core change, then wire Host to read it.

## Module kinds

| Kind       | Runtime                                          | Example                 |
| ---------- | ------------------------------------------------ | ----------------------- |
| Capability | `IModuleCapability` armed via `CapabilityDaemon` | Tessera, Mixdeck, Slate |
| Widget     | `ITileViewFactory` + `TileRuntime`               | Chrono, Canvas          |
| Hybrid     | Both                                             | (future)                |

- **Widgets** = `TileRuntime` overlays (`ITileViewFactory` / `TileViewRegistry`); `TileSurfaceFactory` builds the views. Pulse and Chrono draw themselves on `FramelessTileView`; `TileOverlayWindow` draws the background every widget can choose.
- **Capabilities** = `IModuleCapability` armed in-process; complex flyout/media routing lives in Core platform (`Capabilities/Platform/*`), not duplicated per module.
- **Settings** = JSON via `ModuleSettingsStore`.
- **Styles** = `StyleCatalog` (JaxCore-derived ids) mapped to per-module Avalonia layout factories.
- **Third-party modules**: the SDK contract must never require Host to special-case one tile. See `docs/module-sdk.md`.

### Install stubs and arming

All ten catalog modules (Tessera, Mixdeck, Chrono, Phono, Pulse, Canvas, Inlay, Chord, Substrate, Slate) use a `Tiles/{Id}/` stub: `module.native.json` and a README, nothing else. `ModuleInstaller` copies that stub (or an external package) into `%LocalAppData%\MosaicShell\Modules\{Id}`; `ModuleCatalog.IsInstalled` is just "does that directory exist." Arming a capability adds its id to `CapabilityStore`'s persisted list.

## The Hub

The Hub is the Host's window (`MainWindow`, `ModulePageView`). A left rail (`HubShell/HubRail`) holds Home, Modules,
Widgets, then Settings and About, and folds to icons on a narrow window. There is no Back and no bottom bar.

- **Home**: the welcome, what closing the window does on this desktop (`HubSettingsLayout`), and "Running now": a row
  per module that is on, with its status line (`HubShell/ModuleStatusLine`) and a quick switch. A row turned off there
  stays, faded, while the Hub is open.
- **Modules** and **Widgets**: every capability, or every widget, in one list sorted On, Off, Not added
  (`HubShell/ModuleListOrder`), with a search box, a state chip and one action per row (Turn on, Turn off, Add). The
  row opens the module's page. Add from file installs a third-party package (see `docs/module-sdk.md`).
- **A module's page**: its on switch (`ModuleOnSwitch`: arm or disarm a capability, open or close a widget), then its
  settings, which apply as they change; there is no Save. Remove sits at the foot of the page
  (`ModuleRemovalPolicy`).
- **Settings**: General (what closing the window does, as a radio group; start at sign-in, and
  whether that start stays in the tray; reduce motion), Updates,
  Browser media (Grout's status light, `GroutLight`; in the Store copy also pairing with Grout, `HubSettingsLayout.GroutView`) and
  Diagnostics, folded.
- **First run** (`Install/FirstRunPolicy`, `MainViewModel.FirstRun`): on a new install the Host adds the default
  modules (`Install/DefaultModulesPolicy`), turns them on, and shows one screen with them, each with its switch and,
  for background modules, Show it on screen; Done lands on Home. A new install is one whose data folder held no saved
  settings when the process started (`Program.SettingsSavedAtStart`, read before anything writes), so an update never
  sees it.
- **Tray menu** (`HubShell/TrayMenu`): a checkable item per installed module, then Open MosaicShell and Quit
  MosaicShell, rebuilt whenever a module turns on or off. On GNOME the top bar icon's menu shows the same switches:
  the Shell extension asks the Host (`GnomeHubPresence`, `Modules` and `SetModuleOn` on `org.mosaicshell.Hub`) each
  time the menu opens.
- **Feedback** (`HubShell/HubFeedback`): inline for a control, a toast at the bottom for a finished action (with Undo
  where it applies, `HubToast`), and Home's banner for a problem that lasts (`HubBanner`).

User-facing text says "module", "widget", "on" and "off". The code keeps its names: capability, arm, tile.

## Event flow (Tessera example)

```text
OS (volume key, SMTC, shell hook)
  -> HostServices
  -> TesseraCapability (module hooks + TesseraFlyoutRequestBuilder)
  -> CapabilityFlyoutSession.Route (Core platform)
  -> IFlyoutPresenter (Host Avalonia)
```

Media timeline polling is owned by `IMediaSessionService` and `MediaSessionPlatform`, in one place, not duplicated per module. OSD suppression uses `WindowsShellFlyoutHook` (ModernFlyouts-compatible SHELLHOOK decode) alongside the audio/brightness change sources.

## Tessera (the flagship capability)

Tessera is an **armed capability**, not a widget overlay: while armed it replaces the OS volume/brightness HUD on a best-effort basis, plus drives media/lock/airplane flyouts. It is a from-scratch reimplementation aimed at [JaxCore/YourFlyouts](https://github.com/Jax-Core/YourFlyouts) parity, not a port; the Rainmeter Tessera skin was removed from the working tree at wave B0.

Runtime: `TesseraCapability` (thin) plus `Capabilities/Platform/*` (Core platform) plus `MosaicShell.Core.Modules.Tessera` (request builder, per-style `*Spec`/`*Policy`/`*Catalog` contracts) plus `MosaicShell.Host/Tiles/Tessera/*` (Avalonia layouts, reveal hosts, tween-driven animation).

### Status (honest)

| Area                    | Status                                                                                                                 |
| ----------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| Flyout kinds            | `vol`, `bright`, `media`, `locks`, `flight`                                                                            |
| Media backend           | SMTC, plus the Grout extension for browser tabs and web apps (title, artist, cover, like); UI Automation like fallback |
| Layouts                 | Seven styles (`tessera_layout_fidelity`); Fluent and Meter arranged by settings (`TesseraLook.LayoutFor`)              |
| Placement               | Default centre right; 9-point `Position`; re-anchors after measure                                                     |
| Settings                | Host Tessera panel: flyout scale %, soft frost / baked frost / focus dim                                               |
| OSD suppression         | WinEvent Z-band hide + ShellHook + burst re-resolve; vendor OEM HUDs unsupported                                       |
| Material You to Mixdeck | Opens the native Mixdeck overlay (MVP)                                                                                 |

### Animation model

Every style's per-style facts (which "Animated" meters it addresses, its reveal kind, its rest dimensions, whether it uses stacked HWNDs vs in-layout media, corner radii, and so on) are meant to flow from one place, `TesseraFlyoutTweenTargetCatalog.ResolveProfile`, with every consumer reading that profile rather than re-deriving the same answer locally. This is an actively enforced convention, not just a preference: duplicated per-style dispatch is exactly the failure mode that produces silent drift between what a style's layout does and what its animation policy assumes.

A flyout request names a layout, not a style. Fluent and Meter have settings that rearrange them, and `TesseraLook.LayoutFor` turns a style and its settings into one layout id (for example `FluentTopSplit`), so sizes, motion and window regions follow the settings through the same profile. A saved style that such settings replaced is converted by `TesseraSettings.Upgrade`.

Motion runs in two phases. Phase 1 is a window-level slide and fade driven by Avalonia's real `Animation`/`KeyFrame` API (`FlyoutMotionController.AnimateSteppedAsync`). Phase 2 (when a style has animated targets) reveals per-control content, such as clip, divider, or scale, keyed off a shared `RevealProgress`, and is paced by elapsed time (the interpolated value at each wake-up) so its duration is the planned one. Both phases play the chosen easing curve exactly as picked, entering and leaving; the Hub's Motion section offers a few named looks (`TesseraMotionPresets`) that are just sets of the same settings, with a live preview that samples the same policy functions. Media content fades and clips in place; it does not carry an independent slide direction of its own, since that would disagree with whichever direction the window's own phase-1 motion is configured to enter from.

### Known gaps vs YourFlyouts

- Soft frost / focus dim are Host-native look (Avalonia tint), not a skin port; optional Skia "baked frost" wash is opt-in.
- Full appearance DLC (colors/sizes beyond what Host settings expose) is not implemented.
- Brightness / airplane-mode control has the same Win11-build caveats YourFlyouts itself documents upstream.
- Vendor laptop OEM OSDs (Dell/HP, and others) are not suppressed.
- NowPlaying sources are SMTC and the Grout browser extension (with a UI Automation like-button fallback); there is no Rainmeter-style multi-player `Auto` detection.

External references: [Jax-Core/YourFlyouts](https://github.com/Jax-Core/YourFlyouts) (visual), [ModernFlyouts-Community/ModernFlyouts](https://github.com/ModernFlyouts-Community/ModernFlyouts) (OSD/ShellHook). Browser media and album art: see `docs/parity/smtc-album-art.md`. Any wrong or missing title, artist or cover from a browser tab or web app (PWA) is answered by Grout.

## Other modules

The remaining nine catalog modules follow the same shape (thin `Tiles/{Id}` stub + real code in `host/`), at varying maturity. Their MVP bars and honesty flags (`*_skeleton` / `*_mvp`, verified by companion tests in `HubParityBacklogTests`) are the living source of truth; see `docs/parity/README.md`. This page only summarizes:

| Module    | Kind                | Current shape                                                            |
| --------- | ------------------- | ------------------------------------------------------------------------ |
| Mixdeck   | Capability          | Per-app audio session overlay (mute + volume slider), MVP                |
| Chrono    | Widget              | Eight clocks after ModularClocks, drawn by `ChronoDrawing`, MVP          |
| Phono     | Widget              | Now-playing overlay (SMTC and Grout) with transport controls, MVP        |
| Pulse     | Widget              | Spectrum visualizer (bars, circle, waves) from `IAudioLevelService`, MVP |
| Canvas    | Widget              | CPU/RAM/disk/host system metrics overlay, MVP                            |
| Inlay     | Capability (hotkey) | Hotkey-triggered launcher overlay, MVP                                   |
| Chord     | Capability (hotkey) | Hotkey-triggered action list, MVP                                        |
| Substrate | Capability (hotkey) | Hotkey-triggered mute/volume/brightness tile, MVP                        |
| Slate     | Capability          | Idle-triggered overlay with live clock, MVP                              |

Legacy Rainmeter-era promised behavior for each module (what the original skins did, not how) lives in `docs/legacy/{module}.md`.

## Releases and packaging

End users install via Inno Setup (`MosaicShell-Setup-*.exe`); see `packaging/README.md`. Version tags are date-build (`yyyy.M.d-bN`), not semver. The portable layout (also the Setup staging folder):

```text
Host/MosaicShell.Host.exe   (self-contained win-x64)
Tiles/{Id}/...
VERSION.txt
```

The Host installs modules into `%LocalAppData%\MosaicShell\Modules` (`~/.local/share/MosaicShell/Modules` on Linux) from the release `Tiles/` tree next to it: the defaults (Tessera, Mixdeck) on its first run, any other from the Hub's Modules page.

## Roadmap

Full native supersession (each wave: thin `Tiles/{Id}` stub + real Core/Host code + honest `*_skeleton`/`*_mvp` flags):

| Wave | Module              | Status | Notes                                         |
| ---- | ------------------- | ------ | --------------------------------------------- |
| B0   | Tessera             | Done   | Host capability; stub install                 |
| B1   | Mixdeck             | MVP    | `tile_mixdeck_mvp`; native overlay            |
| B2   | Widgets             | MVP    | Chrono/Phono/Pulse/Canvas stubs + TileRuntime |
| B3   | Hotkey capabilities | MVP    | Inlay/Chord/Substrate                         |
| B4   | Slate               | MVP    | Idle overlay                                  |
| B5   | Hub / repo          | Done   | Host-only docs; Rainmeter trees removed       |

Phase C is post-B5 optional polish, gated by `*_layout_fidelity` flags; never flip one true without a screenshot-level proof:

| Phase | Focus                                | Reference archive                                             | Exit signal                                                        |
| ----- | ------------------------------------ | ------------------------------------------------------------- | ------------------------------------------------------------------ |
| C0    | Archive cross-refs in `docs/legacy/` | Jax-Core org                                                  | Every legacy page links the upstream repo                          |
| C1    | Tessera named styles beyond Fluent   | YourFlyouts                                                   | Done: `tessera_layout_fidelity`; proofs in `.github/res/Tessera/`  |
| C2    | Widget StyleCatalog skins            | ModularClocks / ModularPlayers / ModularVisualizer / Plainext | Per-widget `*_layout_fidelity` flags                               |
| C3    | Capability overlay polish            | YourMixer / ValliStart / Keylaunch / MIUI-Shade / IdleStyle   | Richer Mixdeck/Inlay UX; Chord motion; Substrate tiles; Slate idle |
| C4    | Installer / release                  | Local `Tiles/` stubs + Host zip                               | Host copies native stub only; no `.rmskin`                         |

**Non-goals:** Rainmeter plugins, the CoreShell hub, remote `iwr|iex` install paths, MagickMeter wallpaper blur, full JaxCore GitBook settings parity.

## Further reading

- `docs/development.md`: TDD workflow, dependency hierarchy, and the style-capability rule (ADR-0001) that governs Tessera's per-style code.
- `docs/rules/`, `docs/git-workflow.md` and `docs/adr/`: the short rules, how changes reach `dev` and `main`, and the decision records.
- `docs/tessera-style-profile.md`: the per-style profile ADR-0001 governs, check it before writing another `switch (styleId)`.
- `docs/module-sdk.md`: third-party module contract (manifest, install, factory signatures).
- `docs/capability-platform.md`: the `ICapabilityContext`/`CapabilityFlyoutSession`/`MediaSessionPlatform` API surface.
- `docs/parity/README.md`: living per-module MVP/skeleton bars and honesty-flag conventions.
- `docs/legacy/README.md`: what the Rainmeter-era modules promised, for modules still catching up.
- `docs/release-outstanding.md`: outstanding work after the Inno Setup release path.
- `samples/ExternalSampleModule/`: worked example of the third-party module contract.
