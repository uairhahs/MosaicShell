# Pulse (native-only)

Pulse runs as an Avalonia **widget** via `TileRuntime`.

| Path                                                                 | Role                                               |
| -------------------------------------------------------------------- | -------------------------------------------------- |
| `host/MosaicShell.Host/Tiles/Surfaces/PulseTileView.cs`              | Draws the bars, circle or waves                    |
| `host/MosaicShell.Core/Modules/Pulse/`                               | Styles, layout, and sound levels from the spectrum |
| `host/MosaicShell.Core/Settings/ModuleSettings.cs` (`PulseSettings`) | Look, size and sound settings                      |

The sound is the default output's own: WASAPI loopback on Windows, `parec` on Linux. Choosing a style fills in the other settings.

## Install / start

```powershell
cd host
dotnet run --project Mosaicist -- install-module Pulse
dotnet run --project MosaicShell.Host
```

Host: Library → Pulse → Start.

Promised Rainmeter-era behavior: [`docs/legacy/pulse.md`](../../docs/legacy/pulse.md).

## Credits

The styles follow the presets of [ModularVisualizer](https://github.com/Jax-Core/ModularVisualizer), used under this license:

```text
MIT License

Copyright (c) 2022 JaxCore

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
