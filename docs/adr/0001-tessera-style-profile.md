# ADR-0001: One style profile per Tessera style

- Status: Accepted
- Date: 2026-09-07
- Note: the style list and the unmigrated modules below are as they were on that date. The current styles are in `StyleCatalog`.
- Applies to: `host/MosaicShell.Core/Modules/Tessera/`, `host/MosaicShell.Host/Tiles/Tessera/`

## Context

Tessera ships 11 named styles (`StyleCatalog.IdsFor("Tessera")`: Fluent, Windows11, Gnome, Square,
CoreUI, PlainText, Meter, Compact, ModernFlyouts, MaterialYou, Radial). The question "what does
style X do" was being answered independently in roughly 25 places across about 10 files, each with
its own `switch (styleId)` or `if (styleId == ...)` chain, and nothing checked that the answers
agreed.

That produced a real defect rather than a theoretical one. `TesseraRevealHostFactory.WrapMediaFromCatalog`
forced `fullMediaWidth` to `double.NaN` for MaterialYou, while `ResolveProfile(MaterialYou).MediaWidthDip`
already held the real answer of 60 DIP, and a third site, a slide helper,
hardcoded 60 again. Three places knew one number, one of them was lying, and no test failed.

A second instance was found during the same pass: `StyleRequestsVolumeMediaChrome` was written as
"stacked media strip or in-layout media", which is `!X || X` and therefore always true, so Square
and Radial advertised media chrome they do not have.

The failure mode is structural. Per-style facts are added one at a time, by whoever is implementing
the feature that needs them, in the file they happen to be editing. Nothing pulls them back together.

## Decision

`TesseraFlyoutStyleProfile`, the record struct returned by
`TesseraFlyoutTweenTargetCatalog.ResolveProfile`, is the single source of truth for per-style facts.

1. A new fact about a style is a **new field on the profile**, not a new branch somewhere else.
2. Every consumer is a one-line accessor over a profile field.
3. There is exactly one `switch (styleId)` in the Tessera module and it lives in `ResolveProfile`.
4. When a new field duplicates an answer an existing field already implies, an invariant relating the
   two is added to `TesseraFlyoutStyleProfileConsistencyTests`, which iterates every catalog id and
   fails the build when two tables disagree.

Existing per-style dispatch is migrated in batches. The inventory, batch order, and current state
live in [`docs/tessera-style-profile.md`](../tessera-style-profile.md).

## Consequences

Accepted costs:

- The profile grows wide. That is the point: width in one type is cheaper than depth across ten
  files, because width is greppable and testable and depth is not.
- Some facts genuinely are not structural style facts. Human QA sign-off records
  (such as `TesseraLayoutCoverage.IsLayoutFidelitySignedOff`)
  stay separate. Those exceptions are listed explicitly in `tessera-style-profile.md` so they do not
  read as oversights.
- Modules without a profile type (Phono and Chrono) have the same shape but
  are not migrated. Consolidating them means designing a new abstraction for a different subsystem,
  which was premature. Revisit only when those modules get their own pass.

Gained:

- Adding a style is a `ResolveProfile` entry plus a catalog id, not an archaeology exercise across
  ten files.
- The consistency tests turn "two tables disagree" from a rendering bug found by eye into a build
  failure.

## Enforcement

- `TesseraFlyoutStyleProfileConsistencyTests` (cross-table invariants over every catalog id).
- The style-capability checklist in [`docs/development.md`](../development.md).
- The migration inventory in [`docs/tessera-style-profile.md`](../tessera-style-profile.md), which must
  be consulted before writing another `switch (styleId)`.
