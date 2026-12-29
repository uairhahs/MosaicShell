# Mixdeck (native-only)

Mixdeck runs as an **Avalonia capability** inside `MosaicShell.Host`.

| Path                                                      | Role                                         |
| --------------------------------------------------------- | -------------------------------------------- |
| `host/MosaicShell.Core/Capabilities/BuiltIn/`             | Arm / hotkey (default Ctrl+Alt+X)            |
| `host/MosaicShell.Core/Modules/Mixdeck/MixdeckLook.cs`    | The styles, and what replaces the older ones |
| `host/MosaicShell.Host/Tiles/Surfaces/MixdeckTileView.cs` | Per-app mixer overlay                        |

Styles: Faders (the default), Lines, Fluent and Full screen, which covers the screen (`Tiles/ScreenTileWindow.cs`).

## Install / arm

```powershell
cd host
dotnet run --project Mosaicist -- install-module Mixdeck
dotnet run --project MosaicShell.Host
```

Host: Library → Mixdeck → Arm. Also reachable via the Tessera Material You deep-link.

Promised Rainmeter-era behavior: [`docs/legacy/mixdeck.md`](../../docs/legacy/mixdeck.md).
