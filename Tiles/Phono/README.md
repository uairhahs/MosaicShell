# Phono (native-only)

Phono runs as an Avalonia **widget** via `TileRuntime`.

| Path                                                    | Role                                        |
| ------------------------------------------------------- | ------------------------------------------- |
| `host/MosaicShell.Host/Tiles/Surfaces/PhonoTileView.cs` | The two styles, drawn and kept up to date   |
| `host/MosaicShell.Core/Modules/Phono/`                  | Sizes, older styles, colours from the cover |

What is playing comes from the same service as Tessera: Windows' media controls or MPRIS, plus the Grout extension for
browser players.

## Styles

| Style   | Look                                                                                      |
| ------- | ----------------------------------------------------------------------------------------- |
| Compact | A row: the cover beside the title, artist, progress and buttons                           |
| Square  | The cover fills the widget; pointing at it, or using the keyboard, brings out the buttons |

Either can have a round cover, which gives Square a ring that shows the progress. Both can take their colours from the
cover, have rounder or squarer corners, and leave out the artist or the progress. The heart and thumbs-down show
only where the player has them to press. Clicking the cover, the title or the artist opens the app that is playing.

A saved style that no longer exists opens as the closest of the two: BigCirc and DoubleCirc as Square with a round cover,
Card and Windows11 as Square, Blur as Compact with colours from the cover, and the rest as Compact.

## Install / start

```powershell
cd host
dotnet run --project Mosaicist -- install-module Phono
dotnet run --project MosaicShell.Host
```

Host: Library → Phono → Start.

Promised Rainmeter-era behavior: [`docs/legacy/phono.md`](../../docs/legacy/phono.md).
