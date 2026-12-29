# Canvas (native-only)

Canvas (Plainext) runs as an Avalonia **widget** via `TileRuntime`.

| Path                                                     | Role                                      |
| -------------------------------------------------------- | ----------------------------------------- |
| `host/MosaicShell.Core/Modules/Canvas/`                  | The styles, the figures and their history |
| `host/MosaicShell.Host/Tiles/Surfaces/CanvasTileView.cs` | CPU / RAM / drives / computer name        |

Styles: Trend (the default), Text and Plain. Compact is a setting.

## Install

```powershell
cd host
dotnet run --project Mosaicist -- install-module Canvas
dotnet run --project MosaicShell.Host
```

Host: Library → Canvas → Start.

Promised Rainmeter-era behavior: [`docs/legacy/canvas.md`](../../docs/legacy/canvas.md).
