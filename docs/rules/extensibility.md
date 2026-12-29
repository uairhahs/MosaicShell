# Extensibility

New behavior should plug into an existing seam, not fork a parallel path.

## Preferred seams

1. **Catalog / Spec / Policy** in Core, new module id, glyph, chrome, glass mode.
2. **Capability factory**: `ICapabilityFactory` / built-ins under `Capabilities/BuiltIn`.
3. **Tile view factory**: `ITileViewFactory` / `TileViewRegistry` for widgets.
4. **Host bridges**: `IHostUiBridge`, `IFlyoutPresenter`; Host implements, Core/tests mock.
5. **Install stub**: `Tiles/{Id}/module.native.json` only; runtime stays in `host/`.

## When adding a feature

- Ask: "What Core type would a second Host (or test) read to get the same answer?"
- If the answer is only Avalonia code, extract a Core contract first (TDD rule).
- Prefer small pure helpers over new UI frameworks, extra packages, or copy-paste layouts.
- Third-party modules: follow [Module SDK](../module-sdk.md); do not special-case Host for one tile.

## Do not

- Mark Hub parity `*_mvp` / `*_layout_fidelity` true without [parity bar + proofs](../parity/README.md).
- Add Rainmeter / `.rmskin` / remote `iwr|iex` paths.
- Leave "temporary" Host workarounds without a Core test that would fail if removed.
- Expand scope with drive-by refactors while greening a single contract.
- Re-derive a style's capability locally (`if (styleId == "MaterialYou")`) when the style's profile already has the field. See [Tessera style profile](../tessera-style-profile.md).
