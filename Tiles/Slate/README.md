# Slate (native-only)

Slate covers every screen with a clock when you step away. Any key, click or pointer movement closes it.

| Path                                          | Role                                                  |
| --------------------------------------------- | ----------------------------------------------------- |
| `host/MosaicShell.Core/Capabilities/BuiltIn/` | Watches idle time and the two optional shortcuts      |
| `host/MosaicShell.Core/Modules/Slate/`        | Styles' starting settings, text lines, what closes it |
| `host/MosaicShell.Host/Tiles/Slate/`          | One window per screen, and the drawing of each style  |

## Styles

| Style   | Look                                                                       |
| ------- | -------------------------------------------------------------------------- |
| Square  | A huge hour above the minutes                                              |
| Ninety  | A glowing slanted time over two panels that slide in                       |
| String  | The time in words, over four strips that drop in, with an optional picture |
| CoreUI  | A turning logo, MosaicShell's or your own picture, over two lines of text  |
| Picture | Your picture across every screen, with two lines of text                   |

Choosing a style fills in its colours, background strength and text lines; each can then be changed. A saved style
that no longer exists becomes Square, and the old CustomPaper becomes Picture.

## Install / turn on

```powershell
cd host
dotnet run --project Mosaicist -- install-module Slate
dotnet run --project MosaicShell.Host
```

Host: Library, Slate, Turn on. Shows after the idle timeout (default 5 minutes).

Promised Rainmeter-era behavior: [`docs/legacy/slate.md`](../../docs/legacy/slate.md).

## Credits

The styles follow the look of [IdleStyle](https://github.com/Jax-Core/IdleStyle) by JaxCore, which is licensed under
the MPL-2.0. The code here is MosaicShell's own, and none of IdleStyle's files or pictures are included.
