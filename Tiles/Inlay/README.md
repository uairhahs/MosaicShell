# Inlay (native-only)

Inlay is a command palette: one search field for apps, settings pages, MosaicShell's tiles and controls, sums and commands. It
runs as an **Avalonia capability** inside `MosaicShell.Host`.

| Path                                          | Role                                                           |
| --------------------------------------------- | -------------------------------------------------------------- |
| `host/MosaicShell.Core/Capabilities/BuiltIn/` | Arm / hotkey (default Win+Space, or Ctrl+Alt+Space on Windows) |
| `host/MosaicShell.Core/Modules/Inlay/`        | What it finds, in which order, and what running it does        |
| `host/MosaicShell.Host/Tiles/Surfaces/`       | `InlayTileView`, its rows, and the parts it shares with Chord  |

A new kind of result is an `IPaletteSource`. It gives `PaletteItem`s with their actions, and `InlayTileView` adds it to the
`Palette`. What an action does outside the palette goes through `IPaletteHost`, so sources are tested without a window.

## Install / arm

```powershell
cd host
dotnet run --project Mosaicist -- install-module Inlay
dotnet run --project MosaicShell.Host
```

Host: Library → Inlay → Arm.

Promised Rainmeter-era behavior: [`docs/legacy/inlay.md`](../../docs/legacy/inlay.md).
