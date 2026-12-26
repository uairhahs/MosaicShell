# Chrono (native-only)

Chrono runs as an Avalonia **widget** via `TileRuntime`.

| Path                                                                  | Role                                            |
| --------------------------------------------------------------------- | ----------------------------------------------- |
| `host/MosaicShell.Host/Tiles/Surfaces/ChronoTileView.cs`              | The widget: size, settings, when to draw again  |
| `host/MosaicShell.Host/Tiles/Surfaces/ChronoDrawing.cs`               | Draws the seven clocks                          |
| `host/MosaicShell.Core/Modules/Chrono/`                               | Styles, sizes, words, and how far the hands are |
| `host/MosaicShell.Core/Settings/ModuleSettings.cs` (`ChronoSettings`) | Look, size and time settings                    |

Choosing a style fills in its colours; each can then be changed.

| Style   | Look                                                    |
| ------- | ------------------------------------------------------- |
| Square  | A bold hour above the minutes                           |
| Smart   | The time and seconds, with the date below or above it   |
| Light   | The weekday, the time in words, the time zone, the date |
| Text    | The time in words                                       |
| Measure | A pill that fills up over the minute, upright or lying  |
| Arc     | A ring that fills over the hour, around time or date    |
| Graph   | A clock face with hands, and digits if you want them    |

## Install / start

```powershell
cd host
dotnet run --project Mosaicist -- install-module Chrono
dotnet run --project MosaicShell.Host
```

Host: Library → Chrono → Start.

Promised Rainmeter-era behavior: [`docs/legacy/chrono.md`](../../docs/legacy/chrono.md).

## Credits

The styles follow [ModularClocks](https://github.com/Jax-Core/ModularClocks), used under this license:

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
