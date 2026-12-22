# YourFlyouts official style screenshots

Canonical gallery: [YourFlyouts screenshots](https://github.com/Jax-Core/YourFlyouts/blob/main/Screenshots.md).

Use the upstream gallery for static layout references. MosaicShell's signed-off static
layouts are published in [the Tessera proof gallery](../../.github/res/Tessera/).
Static screenshots do not establish animation parity, which is best effort (see below).

Target on-desktop scale: flyouts are a small fraction of the screen (at most about a fifth of its width). YourFlyouts used heavy acrylic; MosaicShell Host may keep soft frost / its own material language.

## Animation parity (Fancy / Ani=2)

Motion parity with YourFlyouts is best effort. The motion is visually sound, but it has not been compared
frame by frame with a running YourFlyouts instance, and no such comparison is planned. The intended motion is:

| Style      | Phase 1 (slide/fade)                        | Phase 2 (media reveal)                 | Reference              |
| ---------- | ------------------------------------------- | -------------------------------------- | ---------------------- |
| Fluent     | Whole surface, about 40 ms stepped OutQuart | Media width grows after a 100 ms pause | `yf01.png`, `yf02.png` |
| Windows 11 | Same                                        | Media clip height grows vertically     | `yf03.png`             |
| Gnome      | Same                                        | Scale 0.5..1 + opacity on media pill   | layout gallery         |
| PlainText  | Same                                        | Media block fades/clips in place       | layout gallery         |
| Radial     | Same                                        | Ring arc sweeps to level; media fades  | layout gallery         |

Media reveal is fade/clip only across every style; none of them run an independent slide on the media content. An earlier PlainText/Meter/MaterialYou/Radial revision _did_ slide the media panel on top of the phase-1 window motion, but that was a bug (the two motions disagreed in direction whenever the window's own slide wasn't "from the right"), not a deliberate parity choice, and was removed. Radial (upstream Smouti) is no longer a phase-2 no-op: Host addresses its volume ring and side media directly even though Smouti.inc comments its own TweenNode1 binders out. Its row above still needs its own manual compare pass before it can be marked signed off, same as any other style.

Core contracts: `TesseraFlyoutAnimationPolicy`, `TesseraFlyoutTweenEngine`, `TesseraFlyoutRevealSpec`, `TesseraFlyoutHwndRegionSpec`, `TesseraFlyoutTweenTargetCatalog` (single source of truth for which styles/targets phase 2 addresses).

Single-HWND Win11 Fancy applies a Win32 region whose height follows StrokeB (`ResolveWin11BorderHeightDip`) so the Transparent HWND hit-band matches the visible card. The client size stays rest-tall (`Phase2MustNotResizeHwnd`). Stacked native translucency (split HWNDs) is unchanged.

## Stacked native translucency (Fancy) known delta

When Hub **Stacked native translucency** is enabled, Tessera uses **split HWNDs** (volume + media slots). This path intentionally differs from YourFlyouts single-surface Fancy:

| Aspect               | YourFlyouts (single skin)                              | MosaicShell stacked acrylic                                                                            |
| -------------------- | ------------------------------------------------------ | ------------------------------------------------------------------------------------------------------ |
| Phase 1              | Whole card slide/fade                                  | Both HWNDs animate in parallel (`PresenterDrivesMotion`)                                               |
| Phase 2              | Shell border/XOR clip grows with media                 | Media HWND only: `TesseraRevealHost` clip on media panel                                               |
| Win11 XOR / StrokeB  | One border height tracks `(VolumeH+MediaH)*TweenNode1` | Volume HWND static; media HWND vertical clip only                                                      |
| Fluent StrokeB width | Static full width when music visible                   | Volume + media shells stay separate; no shared border growth                                           |
| Dismiss              | Single meter hide                                      | `PrepareExitMotion` + parallel exit per slot; `Hide()` after fade (`TransientDismissMustHideAllSlots`) |

Do **not** expect stacked Fancy to match single-HWND shell clip parity. Single-HWND paths (Fluent, Win11, CoreUI without stacked acrylic) carry the P1-P3 binders in `TesseraRevealHost`.

Sign-off for stacked acrylic: phase-1 sync, clean dismiss (no acrylic ghost), media phase-2 clip on media slot only.
