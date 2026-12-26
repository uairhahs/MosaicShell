# Layout fidelity screenshot checklist

Side-by-side references for flipping `*_layout_fidelity` flags in `HubParityBacklogTests`.
Keep every remaining flag **false** until the matching row is checked with PNG evidence.

Tessera proofs live in `.github/res/Tessera/{StyleId}.png` (not this folder).

Archive references: [Jax-Core](https://github.com/Jax-Core) module READMEs and [legacy/](../../legacy/).

| Module    | Flagship style        | Host surface        | Jax-Core reference | Checklist                                                                               |
| --------- | --------------------- | ------------------- | ------------------ | --------------------------------------------------------------------------------------- |
| Tessera   | Material You + Fluent | `TesseraLayouts`    | YourFlyouts        | [x] All seven styles in `.github/res/Tessera/{StyleId}.png` (`tessera_layout_fidelity`) |
| Chrono    | Square                | `ChronoTileView`    | ModularClocks      | [ ] Arc decoration [ ] Date block typography [ ] Text chrome variant                    |
| Phono     | Compact               | `PhonoStyleFactory` | ModularPlayers     | [ ] Art + transport horizontal [ ] Square/Windows11 vertical presets                    |
| Pulse     | Regular               | `PulseTileView`     | ModularVisualizer  | [ ] Bar spectrum layout [ ] Gradient tinting                                            |
| Canvas    | DEFAULT               | `CanvasTileView`    | Plainext           | [ ] Section density vs Compact                                                          |
| Mixdeck   | Fluent                | `MixdeckTileView`   | YourMixer          | [ ] Color scheme palettes [ ] Session list polish                                       |
| Inlay     | Windows11             | `InlayTileView`     | ValliStart         | [ ] Two-column pins [ ] Catalog search                                                  |
| Chord     | Square                | `ChordTileView`     | Keylaunch          | [ ] Action list [ ] Animation presets                                                   |
| Substrate | Base                  | `SubstrateTileView` | MIUI-Shade         | [ ] SMTC mini-tile [ ] Quick settings grid                                              |
| Slate     | Base                  | `SlateFace`         | IdleStyle          | [ ] Four styles [ ] Clock on the chosen screen [ ] Video deferred                       |

## How to add proof

1. Capture Jax-Core archive screenshot (Rainmeter era) and Host overlay at comparable scale.
2. Save as `{Module}-{Style}-archive.png` and `{Module}-{Style}-host.png`.
3. Link the pair in a PR and only then flip the module's `*_layout_fidelity` flag.

Automated gate: `StyleCatalogCoverageTests` + `TesseraLayoutCoverage` in Core tests.
