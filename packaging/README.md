# Packaging

Builds a UniGetUI-style **Inno Setup** installer and optional portable zip.

## Versioning

Releases use **date-build** tags, not semver:

```text
yyyy.M.d-bN    e.g. 2026.8.23-b1
```

That string is the GitHub release tag, `VERSION.txt`, assembly informational version, and Setup filename (`MosaicShell-Setup-2026.8.23-b1.exe`). Inno `VersionInfoVersion` is a numeric PE field only (`2026.8.23.1`), derived from the same tag.

### Dev builds

A build that is not a release is versioned `0.0.0-dev`, or `0.0.0-dev.<UTC time>.g<commit>` when it is stamped. The
installer and the Hub both rank that below every release, so any release replaces a dev build with no `--force`.

- Never give a dev build a `yyyy.M.d-bN` number. `N` is the release workflow's run number; a made-up one can outrank the
  real release of that day, and then neither the installer nor the Hub will update to it.
- **Linux:** [`linux/install-dev.sh`](linux/install-dev.sh) builds this checkout and installs it over the current copy.
  `build-tarball.sh` stamps the version itself and refuses a release number outside CI.
- **Windows:** leave out `-Version`, which defaults to `0.0.0-dev`.
- A dev build does not look for updates at startup. Go back to a release with **Check for updates** in the Hub, or
  by running the installer again.

## Local

1. Install [Inno Setup 7.1+](https://jrsoftware.org/isinfo.php) (`winget install --id JRSoftware.InnoSetup.7 -e`).
2. From repo root:

```powershell
.\packaging\build-setup.ps1
```

Outputs:

- `packaging/stage/` - Host (self-contained), Tiles
- `packaging/output/MosaicShell-Setup-{version}.exe`

### Setup's look

[`MosaicShell.iss`](MosaicShell.iss) uses Inno's dark style on MosaicShell's violet. `setup/` holds the pictures: `panel-*.png` for the
first and last page and `logo-*.png` for the corner of the others, one size per display scale (100, 125, 150, 200 and 250%).
Setup picks the closest.

### Replacing the browser relay

A browser with Grout keeps `MosaicShell.BrowserRelay.exe` running, and starts it again within a second of losing it. That
used to lock files halfway through an update. So Setup moves the relay's program aside, closes the relays
started from the folder it is installing to, and installs the new program after every other file. A cancelled
install puts the old program back. Uninstall does the same first, so nothing stays behind.

## CI

[`.github/workflows/release.yml`](../.github/workflows/release.yml) installs **Inno Setup 7.1.0** from the upstream GitHub release (SHA-pinned; Chocolatey still only packages 6.x), stamps `yyyy.M.d-b{run_number}`, and attaches Setup.exe + portable zip. Signing is **optional** (deferred): if Azure Trusted Signing secrets/vars are missing, the job publishes unsigned builds.

Unlike UniGetUI's local `scripts/build.ps1` (searches Inno Setup 6 and **soft-skips** if missing), our release job **fails** if `ISCC.exe` is absent.

## Microsoft Store (MSIX)

The Store copy is an MSIX package built from the same stage. The Store signs what it certifies, so this is the one
Windows build that is signed at no cost.

```powershell
.\packaging\build-setup.ps1 -Version "2026.12.20-b40" -SkipInno
.\packaging\build-msix.ps1 -Version "2026.12.20-b40"
```

Output: `packaging/output/MosaicShell-{version}.msix`, **unsigned**. It is for upload to Partner Center only: an
unsigned package cannot be sideloaded, so it is never attached to a GitHub release. The release workflow uploads it as
the `msix-store-upload` workflow artifact. Needs the Windows SDK (MakeAppx).

- [`msix/AppxManifest.xml`](msix/AppxManifest.xml) holds the Partner Center identity and the startup task. Its only
  restricted capability is `runFullTrust`. The Store refused `unvirtualizedResources` (December 2026), so Windows keeps
  the package's registry and AppData writes private to it. Browsers therefore cannot find a native messaging
  host here, so the Store copy listens for Grout on `127.0.0.1` instead, which needs no capability, and the two are
  paired first (Grout's `docs/pairing.md`). It closes
  connections from another person's Windows session unanswered. Setup and the portable zip use native messaging.
- The MSIX version is `yyyy.(M*100+d).N.0` (`2026.12.20-b40` becomes `2026.1220.40.0`): four numbers of at most 65535,
  the fourth 0 as the Store requires, and always higher than the last upload.
- The Host knows when it runs packaged (`AppPackageInfo`): Check for updates opens the Store listing instead of
  downloading Setup, start at sign-in uses the startup task, Grout is paired over the local connection, and the data folder is the package's own
  (`%LocalAppData%\Packages\<package family name>\LocalCache\Local\MosaicShell`), which Windows deletes on uninstall.

### Store disclosures

The Store listing makes promises about what the app does, so a code change can make it wrong. Every PR says in its
description, under **Store disclosure**, whether it needs a new or changed disclosure, or "None". It needs one when it
changes:

- **What MosaicShell reads:** a new kind of data about the person, their apps, windows, devices or input, even if it never
  leaves the computer.
- **What goes over the network:** a new request, a new server, or more in an existing request.
- **What it keeps or registers:** new files outside its own folder, registry values, startup entries.
- **What the package declares:** capabilities, extensions, aliases or startup tasks in `msix/AppxManifest.xml`.
  Restricted capabilities need a written reason in Partner Center.
- **What the listing says:** a feature it describes is added, removed or works differently, or the age rating answers
  change.

Say whether the Store copy is affected: some features, such as the update check, never run there. Update
[`PRIVACY.md`](../PRIVACY.md) and its date in the same PR. The PR from `dev` to `main` gathers the disclosures of every PR
it carries, so whoever submits the package to Partner Center has one list to work from.

## Linux

A per-user tarball and an install script, modeled on SyncLens's.

```bash
packaging/linux/install-dev.sh       # build this checkout and install it for the current user
packaging/linux/build-tarball.sh     # only build; the last line it prints is the tarball's path
packaging/linux/test-install.sh packaging/output/MosaicShell-<version>-linux-x86_64.tar.gz
```

The tarball holds the same `Host/`, `Tiles/` and `VERSION.txt` as the Windows stage, plus `dotnet/`, a
private copy of the .NET runtime that every executable finds relative to itself (`AppHostDotNetSearch=AppRelative`). So
the browser relay and the login entry start without a system .NET or `DOTNET_ROOT`. The browser relay is published into
`Host/` on its own, because `dotnet publish` copies a referenced program's assembly but not its apphost.

[`linux/mosaicist.sh`](linux/mosaicist.sh) installs the latest release for the current user, with no root:

```bash
curl -fsSL https://raw.githubusercontent.com/uairhahs/MosaicShell/main/packaging/linux/mosaicist.sh | bash
```

It installs into `~/.local/lib/mosaicshell`, adds a menu entry, icons and `~/.local/bin/mosaicshell`, and restarts a
running copy on the new version. The download is checked against the release's `SHA256SUMS.txt`. Options:
`--version TAG`, `--force` (after a pipe: `| bash -s -- --force`), `--no-restart`, `--uninstall` (keeps settings and modules). `MOSAICSHELL_RELEASES_URL`
points it at another release source; `test-install.sh` uses that to serve a local release.

CI builds the tarball and runs `test-install.sh` on every push to `dev` or `main` (`package (linux)` in `ci.yml`). The
release workflow builds it, tests it, and attaches it to the release beside Setup.exe, in the same `SHA256SUMS.txt`.

## Signing (deferred)

When you want Authenticode later: [`.github/docs/release-signing.md`](../.github/docs/release-signing.md). Completing A–C there turns signing on automatically.

Local agent follow-ups: [`docs/release-outstanding.md`](../docs/release-outstanding.md).
