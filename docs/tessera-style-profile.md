# Tessera style profile (per-style capability consolidation)

`TesseraFlyoutStyleProfile`, the record struct returned by
`TesseraFlyoutTweenTargetCatalog.ResolveProfile` in
[`host/MosaicShell.Core/Modules/Tessera/TesseraFlyoutTweenTargetCatalog.cs`](../host/MosaicShell.Core/Modules/Tessera/TesseraFlyoutTweenTargetCatalog.cs),
is the **single source of truth** for "what does style X do".

Rule and rationale: the "Style-capability rule" section of [`development.md`](development.md). This page is the concrete map: check it **before** writing another
`switch (styleId)`.

## The rule in one line

A new fact about a style is a **new field on the profile**. Every consumer is a one-line accessor.
The target is exactly one `switch (styleId)` in the Tessera module, living in `ResolveProfile`.

## Why this page exists

Answering "what does style X do" in more than one place lets the answers disagree with no test failing.
For example, MaterialYou's media width was once `60` in the profile, `60` again in a slide helper and
`NaN` in the Host's reveal factory.

## Profile fields

| Field                                            | Answers                                                                                                                                                                                                                                                 |
| ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Targets`                                        | Which `Group=Animated` meters/channels phase 2 drives                                                                                                                                                                                                   |
| `RevealKind`                                     | Which `Apply*Reveal` path renders this style                                                                                                                                                                                                            |
| `VolumeWidthDip` / `VolumeHeightDip`             | Rest size of the volume panel                                                                                                                                                                                                                           |
| `MediaWidthDip` / `MediaHeightDip`               | Rest size of the media panel (`NaN` when unused)                                                                                                                                                                                                        |
| `LayoutKind`                                     | H3 stacked cluster shape (horizontal/vertical, who goes first)                                                                                                                                                                                          |
| `SupportsStackedNativeTranslucency`              | Eligible for H3 multi-window native translucency                                                                                                                                                                                                        |
| `StackedGapDip`                                  | Gap used by the `VerticalVolumeFirst` layout kind                                                                                                                                                                                                       |
| `VolumeCornerRadiusDip` / `MediaCornerRadiusDip` | Design corner radius per stacked panel role, pre-cap                                                                                                                                                                                                    |
| `SupportsCoreUiMultiTile`                        | Is this the CoreUI multi-tile style                                                                                                                                                                                                                     |
| `PhaseTwoWithoutMediaStrip`                      | Phase 2 runs on the volume card with no media strip (Square)                                                                                                                                                                                            |
| `PhaseTwoUsesInLayoutMedia`                      | Media column lives in the volume HWND, not a stacked strip                                                                                                                                                                                              |
| `StatusChipCornerRadiusDip`                      | Status chip corner radius                                                                                                                                                                                                                               |
| `NeedsStrokeBRegion`                             | Needs a dedicated StrokeB HWND region (Windows11 only)                                                                                                                                                                                                  |
| `RequiresMatteChrome`                            | Chrome doesn't cover its full window bounds (MaterialYou's pills, PlainText's slant-clipped card), so it must never request Native Translucency or Skia soft-frost glass; a failed OS composite in the unpainted gap would show raw desktop passthrough |

## What stays outside the profile

- **Computation.** Reveal geometry (`TesseraFlyoutHwndRegionSpec.ResolveRevealRegionDip`,
  `TesseraFlyoutAnimatedTargetSpec`) and cluster math (`TesseraStackedPlacementPolicy`) depend on progress or
  measured sizes, so they stay as code that reads the profile.
- **Sign-off records.** `TesseraNativeTranslucencySignOffPolicy` and `TesseraLayoutCoverage`'s polish and fidelity
  lists say what a person has checked, not what a style does.
- **Fluent's volume slot width** in a stacked cluster includes the divider column
  (`ResolveFluentCollapsedShellWidthDip`), which the profile's plain rest width does not.
- **`TesseraRevealHost.ApplyReveal`** in the Host still branches per style one layer down. A change there should read
  the profile's `RevealKind`, not add another style check.

`TesseraFlyoutStyleProfileConsistencyTests` pins each accessor to its profile field.
