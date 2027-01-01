# MosaicShell

> _Your desktop, composed._

![MosaicShell](.github/res/logo-variants/compact-128.png)

![Version](https://img.shields.io/github/v/tag/uairhahs/MosaicShell?label=Version&style=for-the-badge)
![Downloads](https://img.shields.io/github/downloads/uairhahs/MosaicShell/total?style=for-the-badge)
![Last Update](https://img.shields.io/github/release-date/uairhahs/MosaicShell?label=Last%20Update&style=for-the-badge)
![License](https://img.shields.io/github/license/uairhahs/MosaicShell?style=for-the-badge)

![MosaicShell: your desktop, composed. Tessera volume and media flyouts in the Fluent, Plain Text and Material You styles.](.github/res/promo/hero.png)

---

## Contents

- [About](#about)
- [The Hub](#the-hub)
- [Prerequisites](#prerequisites)
- [Install](#install)
  - [Setup.exe (recommended)](#setupexe-recommended)
  - [Linux](#linux)
  - [Portable zip (advanced)](#portable-zip-advanced)
  - [From source (developers)](#from-source-developers)
- [Known issues](#known-issues)
  - [Browser media: Grout](#browser-media-grout)
  - [YouTube Music: heart and thumbs-down](#youtube-music-heart-and-thumbs-down)
- [Troubleshooting and logs](#troubleshooting-and-logs)
- [Modules](#modules)
  - [Tessera styles](#tessera-styles)
  - [Slate: a full-screen clock](#slate-a-full-screen-clock)
  - [Pulse: your music on the desktop](#pulse-your-music-on-the-desktop)
  - [Chrono: a clock on your desktop](#chrono-a-clock-on-your-desktop)
  - [Phono: what is playing](#phono-what-is-playing)
  - [Mixdeck: a level for each app](#mixdeck-a-level-for-each-app)
  - [Canvas: what your computer is doing](#canvas-what-your-computer-is-doing)
  - [Chord: your apps and folders](#chord-your-apps-and-folders)
  - [Inlay: find or run anything](#inlay-find-or-run-anything)
  - [Substrate: quick settings](#substrate-quick-settings)
  - [Moving and resizing widgets](#moving-and-resizing-widgets)
- [Credits](#credits)
  - [Original project](#original-project)
- [License](#license)

## About

MosaicShell is a desktop shell for Windows and Linux (KDE Plasma and GNOME) built from modules, with no Rainmeter and no `.rmskin`. Some modules work in the background, like Tessera's volume and media pop-ups or the Mixdeck mixer; widgets sit on the desktop. MosaicShell's window, the Hub, lists every module and widget, each with an on switch and a page of its own settings that apply as you change them.

It continues the JaxCore idea of a modular desktop (forked from [Jax-Core/JaxCore](https://github.com/Jax-Core/JaxCore), archived November 2024). Historical Rainmeter sources live in the [Jax-Core archives](https://github.com/Jax-Core).

---

## The Hub

The Hub is MosaicShell's window. A rail on the left holds Home, Modules and Widgets, then Settings and About. It works
from the keyboard too: Tab moves through a page, the arrow keys move between cards, and Left and Right cross between
the rail and the page.

|                                                                                                                                         |                                                                                                                                         |
| --------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------- |
| ![Home: the welcome, what closing the window does, and the modules running now, each with a quick switch.](.github/res/hub/home.png)    | ![Modules: every module, the ones on first, each with its state and one action: Turn on, Turn off or Add.](.github/res/hub/modules.png) |
| **Home** shows what is running now, each with a quick switch.                                                                           | **Modules** and **Widgets** list everything, on first, with one action per row.                                                         |
| ![Tessera's page: a live preview of the flyout, its on switch, then its look, colours, material and size.](.github/res/hub/tessera.png) | ![Settings: what closing the window does, start at sign-in, reduce motion, updates and browser media.](.github/res/hub/settings.png)    |
| **A module's page**: its on switch, then settings that apply as you change them. Tessera's shows its flyout as you pick.                | **Settings**: what closing the window does, start at sign-in, updates and Grout's connection.                                           |

On its first start MosaicShell turns on the default modules, Tessera and Mixdeck, and shows them on one screen, with
Show it on screen to try each. Done takes you to Home.

![First start: "MosaicShell is ready", with Tessera and Mixdeck on, each with Show it on screen, and Done.](.github/res/hub/first-run.png)

With the window closed, MosaicShell keeps running in the tray. Its menu has a switch for each module. On Windows,
left-click the icon instead for a panel of switches that stays open while you turn several on and off; a name in it opens that tile's settings.
On GNOME the switches are in MosaicShell's top bar menu.

![The tray panel: a switch for Tessera and Mixdeck, then Open MosaicShell and Quit MosaicShell.](.github/res/hub/tray-panel.png)

---

## Prerequisites

| Requirement  | Minimum                                                                                                                                                    |
| ------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| OS           | Windows 10 version 2004 (build 19041) or later, x64; or Linux x86_64 with KDE Plasma 6 (checked on 6.6 and 6.8) or GNOME (best effort, last checked on 51) |
| .NET Runtime | None: the Windows and Linux builds both ship their own                                                                                                     |
| .NET SDK     | 11.0, only to build from source                                                                                                                            |
| Browser      | Optional: Edge or Chrome 116 or later (on Linux also Chromium, Brave or Vivaldi), for the Grout extension                                                  |

## Install

### Setup.exe (recommended)

1. Download `MosaicShell-Setup-*.exe` from [Releases](https://github.com/uairhahs/MosaicShell/releases).
2. Run the installer (per-user under `%LocalAppData%\Programs\MosaicShell`).
3. Launch MosaicShell from the Start Menu. Its first start turns on the default modules (Tessera, Mixdeck) and shows
   them on one screen; see [The Hub](#the-hub).

**Check for updates** (Settings, Updates) asks first, then downloads the latest Setup and runs a silent upgrade. MosaicShell also looks for
a newer release when it starts and shows a banner on Home; **Check when MosaicShell starts** turns that off.

Release tags use date-build (`yyyy.M.d-bN`, e.g. `2026.8.23-b1`), not semver.

### Linux

```bash
curl -fsSL https://raw.githubusercontent.com/uairhahs/MosaicShell/main/packaging/linux/mosaicist.sh | bash
```

This installs MosaicShell for your account only, with no root: the app and its own .NET runtime go to
`~/.local/lib/mosaicshell`, with a menu entry and a `mosaicshell` command in `~/.local/bin`, and the default modules
(Tessera, Mixdeck). The download is checked against the release's `SHA256SUMS.txt`. Run the same command again to
update; a running MosaicShell restarts on the new version. To remove it, run the script with `--uninstall` (your
settings and modules are kept):

```bash
curl -fsSL https://raw.githubusercontent.com/uairhahs/MosaicShell/main/packaging/linux/mosaicist.sh | bash -s -- --uninstall
```

What to expect on Linux:

- **KDE Plasma 6 (Wayland):** checked live with Tessera's flyouts (volume, brightness, media, lock keys and
  airplane mode, from the keys), Mixdeck, the Pulse visualizer and the Grout browser bridge. Plasma's own volume
  and brightness pop-ups are hidden while Tessera is on.
- **GNOME (Wayland, best effort):** GNOME support is kept working where it can be, but changes are no longer tested
  on GNOME before release, so a release may break something here. Please report it if one does. As last checked on
  GNOME 51, Tessera's volume, media, lock key and airplane mode flyouts, Slate's idle clock and the system accent
  colour work. MosaicShell installs a small GNOME Shell extension that hides GNOME's own
  volume and brightness pop-ups while Tessera is on, and shows MosaicShell's icon in the top bar while it runs, with
  a switch for each module, Open MosaicShell and Quit MosaicShell. GNOME loads the extension after you log out and
  back in once; until then, open the Hub from the application menu, and a second launch brings the running
  MosaicShell forward. Not yet on
  GNOME: media keys and global shortcuts (including Mixdeck's Ctrl+Alt+X), the brightness flyout and Slate's
  fullscreen check.
- **Other modules and desktops:** the other modules, and desktops other than Plasma and GNOME, have not been checked
  on Linux yet.
- **Updates:** **Check for updates** in the Hub's Settings asks before it installs a newer release, then restarts
  MosaicShell on it. Running the install command again does the same.
- **Start at login:** **Start MosaicShell when I sign in** in the Hub's Settings writes an entry to
  `~/.config/autostart`, as it adds a Startup shortcut on Windows. **Start minimized to the tray** below it
  keeps the Hub window closed at sign-in.

### Portable zip (advanced)

Download `MosaicShell-Portable-*.zip` (Windows), extract, and run `Host\MosaicShell.Host.exe`. Its first start adds the default modules (Tessera, Mixdeck) from the bundled `Tiles\` folder; add others from the Hub's Modules page.

### From source (developers)

```powershell
cd host
dotnet test MosaicShell.Core.Tests
dotnet run --project MosaicShell.Host
```

The first start adds the default modules (Tessera, Mixdeck) from the repo's `Tiles/` folder; add others from the Hub's Modules page. The same commands work on Linux from a shell. Local Setup and Linux tarball builds: [packaging/README.md](packaging/README.md).

See [host/README.md](host/README.md) and [`.github/docs/parity.md`](.github/docs/parity.md).

**Honest MVP vs fidelity:** `tile_*_mvp` flags mean wiring, settings, and flagship behavior slices are in place, not full Jax-Core visual parity. Tessera layout is signed off (`tessera_layout_fidelity`; proofs in [`.github/res/Tessera/`](.github/res/Tessera/)). Other `*_layout_fidelity` flags stay false until in-repo screenshot proofs exist (see [`.github/docs/parity.md`](.github/docs/parity.md)). The Host installs modules from the bundled `Tiles/{Id}/` stub: the defaults on its first run, others from the Hub's Modules page.

---

## Known issues

### Browser media: Grout

If the media flyout shows a missing or wrong title, artist or cover for a browser tab or an installed web app (PWA),
install **Grout**, MosaicShell's own companion extension. Grout reads the title, artist and cover straight from the
player page, which is more reliable than what the browser reports to Windows (YouTube Music in particular often
reports a site-suffixed title or no artist). Get it from the link in the next section.

### YouTube Music: heart and thumbs-down

With the **Grout** browser extension installed, the heart and thumbs-down show and change the real state of the
track whatever the browser window is doing: covered by other windows, minimised, or in another tab. MosaicShell
registers Grout's connection for your account when it starts, so installing the extension is the only step, and it
needs no administrator rights. The Microsoft Store copy is paired once instead: in Settings, Browser media, choose
**Pair Grout**, then **Pair with MosaicShell** in Grout's popup, and confirm in both that they show the same code. Get Grout from its
[Chrome Web Store listing](https://chromewebstore.google.com/detail/grout/pcjkacalabdgejinbmfdejicfhlonnpf); Edge
installs it from the same page once you allow extensions from other stores. Grout runs only on YouTube Music, YouTube, Spotify and SoundCloud, and talks only
to MosaicShell on your computer.

On Linux, MosaicShell registers Grout's connection for Edge, Chrome, Chromium, Brave and Vivaldi in the same way. On
Plasma it also publishes each Grout tab as a media player of its own, in place of the browser's, so Plasma's media
controls see the right title and the full-size cover. GNOME has no way to replace the browser's player, so there its
media controls keep the browser's own.

Without Grout on Windows, MosaicShell falls back to reading the player's buttons through Windows accessibility, which needs
nothing installed but sees only a window that is on screen. A browser stops updating the page of a window it
cannot see, so the buttons would show a state that may no longer be the page's; MosaicShell offers nothing rather
than a wrong state. The fallback does not work when:

- **The window is covered or minimised.** The buttons come back a few seconds after the window is visible again.
- **The player is in a background tab.** Only the tab being shown can be read.
- **The window is narrow.** YouTube Music takes the buttons out of its player bar in a narrow window.

---

## Troubleshooting and logs

MosaicShell writes diagnostic logs to `%LocalAppData%\MosaicShell\Cache\` on Windows and
`~/.local/share/MosaicShell/Cache/` on Linux (for example `flyout.log` for the Tessera flyouts). Logs stay on your computer; nothing is uploaded. Attach the relevant log when you open an issue.

- Every line carries the date, time, a per-run id and a level (`DEBUG`, `INFO`, `WARN`, `ERROR`), so runs can be
  told apart.
- Each log is capped at 4 MB plus one `.1.log` backup, so logs never grow without bound.
- Release builds record `INFO` and above. The detailed flyout trace is `DEBUG`, and it includes track titles and
  artists, so it is off unless you ask for it.

| Environment variable    | Effect                                                                                                                            |
| ----------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| `MOSAICSHELL_LOG_LEVEL` | `debug`, `info`, `warning` or `error`. Set `debug` to record the detailed flyout trace in a release build.                        |
| `MOSAICSHELL_HOME`      | Moves the whole data folder (settings, modules and logs) from `%LocalAppData%\MosaicShell` (Linux: `~/.local/share/MosaicShell`). |

To capture a detailed trace once, start the Host from PowerShell:

```powershell
$env:MOSAICSHELL_LOG_LEVEL = "debug"
& "$env:LocalAppData\Programs\MosaicShell\Host\MosaicShell.Host.exe"
```

On Linux, quit MosaicShell first from its icon (in the tray on Plasma, in the top bar on GNOME), then:

```bash
MOSAICSHELL_LOG_LEVEL=debug mosaicshell
```

---

## Modules

Every catalog module ships as a thin `Tiles/{Id}` install stub (`module.native.json` + README). Runtime code lives under `host/`.

![The ten MosaicShell modules: Tessera, Mixdeck, Inlay, Slate, Chord, Substrate, Pulse, Chrono, Phono and Canvas.](.github/res/promo/tiles.png)

| Module    | Description                                                       | License |
| --------- | ----------------------------------------------------------------- | ------- |
| Tessera   | Volume, brightness and media pop-ups in place of the system's own | MPL-2.0 |
| Mixdeck   | A volume mixer with four styles and a level for each app          | MPL-2.0 |
| Inlay     | A command palette for apps, settings, sums and commands           | MPL-2.0 |
| Slate     | A full-screen clock with four styles for when you step away       | MPL-2.0 |
| Chord     | A launcher for named actions and apps                             | MPL-2.0 |
| Substrate | Quick settings: volume, brightness and what is playing            | MPL-2.0 |
| Pulse     | Audio visualizer widget with six styles                           | MIT     |
| Chrono    | Clock widget with seven styles                                    | MIT     |
| Phono     | Media player widget                                               | MIT     |
| Canvas    | System information widget with three styles                       | MIT     |

Mixdeck, Inlay, Chord and Substrate open with a shortcut. The same shortcut closes them, as do Esc, a click
anywhere else and the Dismiss button. The pin beside Mixdeck's button keeps it open while you use other windows.

### Tessera styles

![Tessera in its seven flyout styles: Fluent, Material You, Gnome, Meter, CoreUI, Radial and Plain Text, with Fluent and Meter in other arrangements.](.github/res/promo/tessera-styles.png)

Fluent and Meter have settings of their own on Tessera's page. Fluent's volume slider can sit beside or above the player,
as one card or two, with or without the progress bar, and with the cover on either side. Meter's bar can be a pill, wide,
square or round. For the bar alone, turn off **Media controls on the volume pop-up**. Plain Text is only characters: drag
its slashes to change the volume or the place in the track.

On a new install the flyouts show at the right edge of the screen, halfway down; Tessera's page moves them to any of
nine places. They use **Native Translucency**: Windows 11, or Plasma's Blur effect, blurs the desktop behind
them. Where the system has no blur they show Tessera's own frost instead. If it does not look right on your computer,
pick **Frosted** or **Solid** under Material on Tessera's page, and please
[report it](https://github.com/uairhahs/MosaicShell/issues) with your graphics card and `flyout.log` (see
[Troubleshooting and logs](#troubleshooting-and-logs)). Updating keeps the material you already have.

### Slate: a full-screen clock

![Slate in its four styles: Base, String, CoreUI and Picture.](.github/res/promo/slate-styles.png)

Slate covers every display when the computer has been idle for a while, five minutes unless you change it, and closes on
any key, click or pointer movement. Its page sets the style, the lines of text, the colours, your own picture, which
display shows the clock, and shortcuts to show or pause it.

### Pulse: your music on the desktop

![Pulse in its six styles: Regular, Gradient, Circ, Smooth, Screen and Boxes.](.github/res/promo/pulse-styles.png)

Pulse draws the spectrum of the sound that is playing, as bars, a circle, waves, a soft orb or a mosaic of boxes. Choosing a style fills in the colours,
sizes and motion; each can then be changed. Boxes never plays the same way twice: sound passes from box
to box and leaves the mosaic changed, and its outer corners can be rounded, together or one by one. Any style can be **Invisible when
there is no sound**. The sound is analysed on your computer and never recorded or sent.

### Chrono: a clock on your desktop

![Chrono in its seven styles: Square, Smart, Text, Arc, Graph, Light and Measure.](.github/res/promo/chrono-styles.png)

Choosing a style fills in the colours and sizes; each can then be changed. Smart's date goes above or below the time, Arc's
ring goes around the time or only the date, and Graph can show the digital time inside or below its face.

### Phono: what is playing

![Phono in its two styles, Compact and Square, with a round cover, colours from the cover, and Square's buttons.](.github/res/promo/phono-styles.png)

Compact is a small row; Square is the cover itself, and its buttons appear when you point at it. Either can have a round
cover or take its colours from the cover, and you can leave out the artist or the progress. The heart and
thumbs-down show where the player has them to press. Click the cover, title or artist to open the app that is playing.

### Mixdeck: a level for each app

![Mixdeck in its four styles: Faders, Lines, Fluent and Full screen.](.github/res/promo/mixdeck-styles.png)

Mixdeck's Faders style has an upright fader for each app, Lines a fine line under a large figure for the main volume, and
Fluent accent lines with one-colour icons. Full screen dims the desktop and puts white lines on it. Drag a level, or click an icon to mute.

### Canvas: what your computer is doing

![Canvas in its three styles, Trend, Text and Plain, and Compact.](.github/res/promo/canvas-styles.png)

Canvas's Trend style draws the processor and memory over the last minute, or up to the last hour. Text lists the figures, and
Plain writes them on the wallpaper with bars made of slashes. A figure turns orange from 90%. Compact leaves only the figures.

### Chord: your apps and folders

![Chord in its two styles, Grid and Dock, and finding an app by typing.](.github/res/promo/chord-styles.png)

Chord shows your actions as tiles, with the icons your system uses for them. Click one, or type part of its name and press Enter; the arrow keys move the highlight.
An app that is already open comes to the front instead of starting again, on Windows and KDE Plasma; Ctrl+N opens another window of it.
Its Grid style opens in the middle of the screen and Dock as one row at the bottom. It closes once something opens, or when you press its shortcut again.

An action can have a shortcut of its own, which opens it, or shows its open window, without Chord; add one on Chord's page. A short notice then says what
opened, at the bottom, in the middle or at the side of the screen, or not at all.

### Inlay: find or run anything

![Inlay open, finding an app by typing, the volume as a bar in its list, and the answer to a sum.](.github/res/promo/inlay.png)

Press Meta+Space (Ctrl+Alt+Space on Windows, where you can also choose Win+Space, which works except while an app that runs as administrator is in front) and type. Inlay lists apps, settings pages, MosaicShell's own tiles and commands
such as Lock or Restart, the best match first, with what you use most moved up. Enter does the obvious thing and Ctrl+K lists
the rest, such as pinning an app or adding it to Chord. Commands that could lose work ask first.

- **An app that is already open** comes to the front instead of starting again, on Windows and KDE Plasma. Ctrl+N opens
  another window of it.
- **Sums:** `18% of 249.99` or `3 x 4` shows the answer, and Enter copies it.
- **Volume and brightness** are bars in the list. The left and right arrow keys change them.
- **One kind of thing only:** start with `$` for settings pages, `=` for a sum, `>` to run a command in a terminal, or `?` to
  search the web.

A web search is always the last result. Nothing is sent until you choose it, and it then opens in your browser with the search
engine set on Inlay's page.

### Substrate: quick settings

![Substrate over the dimmed desktop, with dark and with light cards.](.github/res/promo/substrate.png)

Substrate dims and blurs the desktop and slides its cards in at the top right, under the time: buttons for mute, Mixdeck,
Chord and Slate, bars for the brightness and volume, and the player from Tessera's Fluent style. The player follows
Tessera's settings for the cover's side, the progress and the accent. While Substrate is open, Tessera does not also pop up for
the volume, the brightness or a new track. Esc or a click beside the cards closes it.

### Moving and resizing widgets

Drag a widget to move it, or drag an edge or corner to resize it. Pulse, Chrono, Phono and Canvas scale their drawing to fit. Widgets come
back where you left them the next time MosaicShell starts. So do Mixdeck, Inlay and Chord when you open them again; Chord goes back
to its own place when you change its style.

To keep a widget from being moved or resized by accident, right-click it and choose **Lock in place**. Choose it again to unlock the
widget. Its buttons work as before, and it stays locked after a restart.

Each widget's page has a Background: None, Solid, Frosted, or Native Translucency where the system can blur what is behind
a window. Chrono and Pulse start with None, Canvas and Phono with Native Translucency.

---

## Credits

### Original project

MosaicShell is a fork of [JaxCore](https://github.com/Jax-Core/JaxCore) by [@EnhancedJax](https://github.com/EnhancedJax), archived November 2024. Historical Rainmeter plugin credits: [Jax-Core](https://github.com/Jax-Core).

---

## License

See [LICENSE](./LICENSE).
