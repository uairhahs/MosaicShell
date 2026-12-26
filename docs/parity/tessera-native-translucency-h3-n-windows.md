# Tessera H3 (a): N FlyoutWindows for stacked native translucency

**Decision (2026-08-23):** option **(a)** from [tessera-native-translucency-spike.md](tessera-native-translucency-spike.md). Each logical panel gets its own top-level `FlyoutWindow` with rounded native translucency. Option (b) one-HWND inner seams is rejected.

**Prerequisite:** H2 PASS on Win11 (signed 2026-08-23).

## Goal

Under `--tessera-native-translucency`, stacked volume+media (`showMediaStrip=1`) and later CoreUI multi-tile shells render as **N separate acrylic HWNDs** instead of one Skia frost shell.

New installs start with Native Translucency; frost is the fallback where the system has no blur. Hub **Native Translucency** toggle persists `UseNativeTranslucency` when Win11 eval is signed off. Do not flip Hub `*_mvp` or `tessera_layout_fidelity` for acrylic.

## Core contracts

| Type                                                                                                                              | Role                                                        |
| --------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------- |
| [`TesseraNativeTranslucencyStackedPolicy`](../../host/MosaicShell.Core/Modules/Tessera/TesseraNativeTranslucencyStackedPolicy.cs) | When N-window mode applies; panel roles; slot keys; z-order |
| [`TesseraNativeTranslucencyPolicy`](../../host/MosaicShell.Core/Modules/Tessera/TesseraNativeTranslucencyPolicy.cs)               | Single-shell acrylic only (`showMediaStrip=0`)              |

**Mutual exclusion:** `IsEligible` (single NativeTranslucency) and `UseMultiWindow` (stacked NativeTranslucency) cannot both be true for the same payload.

## Phased Host work

### Phase 1: volume+media strip (priority)

**Styles (names of that time; Windows11, Square, Compact and ModernFlyouts are now settings of Fluent and Meter):** Fluent, Windows11, Meter, Radial, Square, Compact, ModernFlyouts, Gnome (any layout using `ShowMediaStrip` + horizontal stack).

**Panels:** `Volume` + `Media` (two HWNDs).

**Host seams to extend:**

1. **`AvaloniaFlyoutPresenter`**
   - Register windows by slot key (`Tessera:vol`, `Tessera:media`) not only `Tessera`.
   - `ShowOrUpdateCore`: when `UseMultiWindowFromPayload`, split `BuildContent` into per-panel roots; Present all slots; Patch volume slot only for high-frequency updates.
   - `IsVisible("Tessera")`: true if any Tessera slot is effectively showing.
   - `Hide` / `TransientDismiss`: hide all slots in the session.
   - Restack every slot above the focus dim (reuse `RestackAboveDim` pattern).

2. **Layout split helpers (Host)**
   - Extract volume-only and media-only builders from existing `TesseraLayouts.*` stacked branches (no duplicate VM; shared `TesseraFlyoutViewModel`).
   - Volume slot: `TesseraLiveHost` + pump owner.
   - Media slot: satellite panel; timeline/scrub bindings via shared VM + live ambient.

3. **Placement**
   - Anchor from `FlyoutRequest` (monitor, XPad, YPad, AniDir).
   - Style-specific horizontal offsets so volume+media visually match current single-HWND layout (measure from existing stacked layouts).

4. **Glass**
   - Each slot: `TesseraFlyoutGlassMode.NativeTranslucency`, skip inner Skia slab (same as H1 single-shell).
   - Meter inner glass suppression applies per slot.

### Phase 2: CoreUI multi-tile

Flip `TesseraNativeTranslucencyStackedPolicy.CoreUiMultiWindowEnabled` after phase 1 sign-off.

**Panels:** `Device` + `Volume` + `Media` (three HWNDs).

Same presenter/session rules as phase 1.

## Session invariants (must hold)

| Invariant                                            | Source                                                |
| ---------------------------------------------------- | ----------------------------------------------------- |
| One focus dim per Tessera session                    | Existing `SyncFocusDim`                               |
| All flyout slots above the focus dim                 | `TesseraNativeTranslucencyStackedPolicy` z-order rank |
| Clicks outside pass through to the window underneath | `TesseraFocusDimPolicy`                               |
| Transient dismiss hides all slots, does not Close    | `AvaloniaFlyoutPresenter`                             |
| Each slot reuses its own HWND                        | `AvaloniaFlyoutPresenter`                             |
| Volume slot owns live pump                           | `AvaloniaFlyoutPresenter`                             |
| High-frequency Update coalesces before UI Post       | `TesseraFlyoutUpdateDispatchGate`                     |

## Manual sign-off (H4 ship gate)

**Status: PASS (2026-08-23, Win11).** Styles: Meter, Gnome, Compact, Modern Flyouts (volume+media strip).

The recorded results. Clicks outside a flyout dismissed it at the time; they pass through now.

| Check                       | Pass criteria                                                          | 2026-08-23 |
| --------------------------- | ---------------------------------------------------------------------- | ---------- |
| Two acrylic corners visible | Volume and media each show rounded native translucency on Win11        | Pass       |
| Z-order                     | Volume thumb usable; no slot paints under the focus dim                | Pass       |
| Outside click               | Click outside both panels dismisses; click inside either keeps session | Pass       |
| Focus dim                   | Dim + all slots dismiss together on timer / outside click              | Pass       |
| Live pump                   | Media timeline advances; volume keys/wheel update volume slot          | Pass       |
| Rapid volume drag           | No dispatcher flood; no acrylic brush death                            | Pass       |
| Restyle / Try now           | Slot HWNDs reuse; no orphan stacked window                             | Pass       |
| Frost fallback              | Flag off or `--tessera-software-render`: stacked frost unchanged       | Pass       |

## TDD loop per phase

1. Extend Core policy + failing test in `MosaicShell.Core.Tests`.
2. Implement minimal Host change to go green.
3. Manual Win11 row in table above.
4. Only then enable next style or CoreUI phase 2.

## Related

- Spike tracker: [tessera-native-translucency-spike.md](tessera-native-translucency-spike.md)
- H2 evaluation: [single-shell evaluation results](tessera-native-translucency-spike.md#h2-manual-evaluation-checklist-before-ship)
