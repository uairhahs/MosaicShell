# Substrate (native-only)

Substrate runs as an **Avalonia capability** inside `MosaicShell.Host`.

| Path                                                        | Role                                       |
| ----------------------------------------------------------- | ------------------------------------------ |
| `host/MosaicShell.Core/Capabilities/BuiltIn/`               | Arm / hotkey (default Ctrl+Alt+Q)          |
| `host/MosaicShell.Host/Tiles/Surfaces/SubstrateTileView.cs` | The cards: buttons, bars and the player    |
| `host/MosaicShell.Host/Tiles/ScreenTileWindow.cs`           | The dimmed screen that Mixdeck can use too |

## Install / arm

```powershell
cd host
dotnet run --project Mosaicist -- install-module Substrate
dotnet run --project MosaicShell.Host
```

Host: Library → Substrate → Arm.

Promised Rainmeter-era behavior: [`docs/legacy/substrate.md`](../../docs/legacy/substrate.md).
