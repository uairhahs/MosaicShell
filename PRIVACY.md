# MosaicShell privacy policy

_Last updated 30 December 2026._

MosaicShell is a desktop shell that runs on your own computer. It has no account, no server of its own, no analytics
and no advertising. What it reads to show its flyouts and widgets stays on your computer, apart from what is described
under "What goes over the network".

This policy covers every copy of MosaicShell: the Microsoft Store copy, Setup, the portable zip and the Linux build.

## What MosaicShell reads on your computer

Only what its modules need, and only while they are switched on:

- **What is playing:** the title, artist, album, cover and playback state that media apps report to Windows' media
  controls (on Linux, MPRIS), to show them in the media flyout and the Phono widget.
- **Browser music:** with the Grout browser extension installed, the same details for YouTube Music, YouTube, Spotify
  and SoundCloud, which Grout sends over the browser's native messaging channel. The Microsoft Store copy gets
  them over an encrypted connection inside your computer instead (`127.0.0.1`), and only from a browser you paired by
  comparing a code. Without Grout, on Windows, MosaicShell
  reads the playing browser window's accessibility information to find YouTube Music's like and dislike buttons, and
  presses one only when you ask it to. What Grout itself reads is described in
  [Grout's privacy policy](https://github.com/uairhahs/Grout/blob/main/PRIVACY.md).
- **Open windows, when you open the player or an app from Inlay or Chord:** clicking the cover, title or artist in the media
  flyout, or opening an app in Inlay, in Chord or with its Chord shortcut, looks through the titles and program names of your
  open windows once, to bring the right one to the front. Nothing about them is kept.
- **Sound:** your audio devices and their volume; for Mixdeck, which apps are playing sound, with their names, icons
  and volumes; for Pulse, the sound level of what is playing (to draw the visualizer, never recorded).
- **Display:** screen brightness, and whether a full-screen app is in front (so flyouts can stay out of its way).
- **Keyboard:** the volume, media and lock keys, through a keyboard hook, so MosaicShell's flyouts can replace the
  system's own. The hook reacts only to those keys and to the shortcuts you set for modules; it records and keeps no
  key presses.
- **System information:** for the Canvas widget, figures such as processor and memory use; for Slate, how long the
  computer has been idle, whether media is playing and the battery level.
- **Pictures:** for Slate, the picture you choose for it, opened from where it is on your computer.
- **Apps:** for Inlay, the shortcuts in your Start menu, or on Linux the `.desktop` files of the installed apps and settings
  pages, with their icons. For Chord, the icons of the apps, files and folders you add to it.
- **What you type in Inlay:** only to find what you are looking for. It is not kept, unless you choose to keep the last search
  for up to 90 seconds, and then only in memory.

## What goes over the network

- **Cover art.** When a media app or Grout reports a cover by its web address, MosaicShell downloads that image to show
  it. It connects only to public addresses, sends no cookies or credentials, and keeps the image in memory (on Linux,
  the current cover is also saved in MosaicShell's own folder so other apps can show it).
- **Updates, outside the Store.** Setup, the portable zip and the Linux build ask GitHub's releases for a newer version
  once at each start, and when you press Check for updates in the Hub. The request says only which MosaicShell version
  is asking. Turn off **Check when MosaicShell starts** (Settings, Updates) to stop the check at start. On Windows,
  Setup is downloaded if you choose to install it; on Linux, the install script that came with MosaicShell downloads the
  release from GitHub when you choose to. The Microsoft Store copy never does this; the Store updates it.

- **Web searches you choose.** When you pick **Search the web** in Inlay, your browser opens the search engine you set there with
  the words you typed. Nothing is sent while you type, and MosaicShell itself makes no request.

Nothing MosaicShell reads about your music, apps, devices or keys is sent anywhere.

## What MosaicShell keeps

Settings, installed modules and logs are kept in MosaicShell's own folder on your computer: `%LocalAppData%\MosaicShell`
on Windows, `~/.local/share/MosaicShell` on Linux. The Microsoft Store copy keeps them in the folder Windows gives its
package, under `%LocalAppData%\Packages`. The logs record what MosaicShell itself did (for example, that a
flyout was shown, or that a module's shortcut opened it) so that problems can be reported; they do not contain track
titles or what you type. Nothing is synced to any account.

To put what you use most first, Inlay keeps which of its results you opened, how often and when last, in `inlay-used.json` in
that folder. Turning off **Put what you use most first** on Inlay's page deletes it.

The Microsoft Store copy also keeps, for each browser you pair with Grout, the browser's name, the day you paired and a
secret key, in a file that Windows encrypts for your account. **Forget** in Settings deletes it.

So that browsers can find it for Grout, every other copy of MosaicShell registers itself as a native messaging host for
the current user: two registry values on Windows (one for Chrome, one for Edge), and a small file in each supported browser's
settings folder on Linux. If you turn on start at sign-in, it adds a startup entry for your account.

Uninstalling MosaicShell leaves this folder, so that settings survive a reinstall. Deleting it removes everything
MosaicShell kept. Windows deletes the Microsoft Store copy's folder when you uninstall it.

## Sharing and selling

MosaicShell does not sell, share or transfer any data to anyone, and does not use it for advertising or any purpose
other than showing its flyouts and widgets.

## Changes and contact

If this policy changes, the new version is published here with a new date. Questions and reports:
<https://github.com/uairhahs/MosaicShell/issues>. MosaicShell's source code is at
<https://github.com/uairhahs/MosaicShell>.
