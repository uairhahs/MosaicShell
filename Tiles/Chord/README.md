# Chord (native-only)

Chord runs as an **Avalonia capability** inside `MosaicShell.Host`.

| Path                                                    | Role                                  |
| ------------------------------------------------------- | ------------------------------------- |
| `host/MosaicShell.Core/Capabilities/BuiltIn/`           | Arm / hotkey (default Ctrl+Alt+K)     |
| `host/MosaicShell.Core/Modules/Chord/`                  | Finding an action, and Chord's styles |
| `host/MosaicShell.Host/Tiles/Surfaces/ChordTileView.cs` | The actions as tiles, with search     |

Its styles are Grid, in the middle of the screen, and Dock, one row at the bottom. Each tile shows the app's own
icon, or its first letter when the system has none.

An action can have its own shortcut (`ChordCapability`). It opens, or shows the app's open window, without Chord, and
`host/MosaicShell.Host/Capabilities/LaunchNoticeWindow.cs` says for a moment what opened.

## Install / arm

```powershell
cd host
dotnet run --project Mosaicist -- install-module Chord
dotnet run --project MosaicShell.Host
```

Host: Library → Chord → Arm.

Promised Rainmeter-era behavior: [`docs/legacy/chord.md`](../../docs/legacy/chord.md).
