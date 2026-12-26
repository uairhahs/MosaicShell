# Development guide (TDD, hierarchy, extensibility)

This guide describes MosaicShell's development contracts: test-first behavior changes,
the Core-to-Host dependency hierarchy, and extensible module design. The requirements
and commands below are self-contained and apply to a standard repository checkout.

Goal: **generated and hand-written code stay in the same shape**, so each feature leaves a testable contract instead of Host-only tech debt.

---

## Dependency hierarchy

```text
Tiles/{Id}/                 install stubs only (module.native.json + README)
        │
        ▼
MosaicShell.Core            catalogs, *Spec / *Policy, services, capabilities, settings
        ▲
        │  ProjectReference only this way
        │
MosaicShell.Core.Tests      asserts Core; Hub parity honesty gates
MosaicShell.Host            Avalonia hub, flyouts, tile surfaces (reads Core)
```

## Hard rules

1. **Core never references Avalonia or Host.** Pure .NET + Windows service adapters that stay UI-agnostic.
2. **Host never invents a second source of truth** for alphas, sizes, hex, glass modes, glyph ids, or composition hints. Those belong in Core `*Spec` / `*Policy` / `*Catalog` / `HostPlatform/*Policy`.
3. **`Tiles/{Id}/` is not the runtime.** Runtime lives under `host/`. Stubs exist so install/`ModuleCatalog.IsInstalled` works.

See also [`architecture.md`](architecture.md), [`module-sdk.md`](module-sdk.md), and
[`tessera-style-profile.md`](tessera-style-profile.md) (per-style capability consolidation).

---

## TDD workflow (required)

Every behavior change that affects chrome, policy, parity, or capability shape:

1. **Contract**: add or extend a type in `host/MosaicShell.Core` (`*Spec`, `*Policy`, catalog entry, builder, pure helper).
2. **Failing test**: `host/MosaicShell.Core.Tests` asserts the contract (FluentAssertions + xUnit).
3. **Confirm red**: `dotnet test` on the new/changed tests.
4. **Green**: minimal Core implementation, then Host wiring that _reads_ the contract. The step is not done until
   production code calls the contract, in the same PR: its own tests do not count as a use (see [Dead code](#dead-code)).
5. **Refactor**: only while green; no drive-by cleanups in the same step.

```powershell
dotnet test host/MosaicShell.Core.Tests --filter "FullyQualifiedName~YourNewTests"
dotnet build host/MosaicShell.Host
# optional local run
dotnet run --project host/MosaicShell.Host
```

**Host tests:** `host/MosaicShell.Host.Tests` runs the flyout presenter under Avalonia headless (xunit v3,
`[AvaloniaFact]`), with no desktop session. Derive tests from `HeadlessHostTest` so settings and logs resolve under
a temp root, and use `HeadlessPump` to let timers and the entrance fade complete. The project builds the Host in
Release so a running Debug Host is not stopped. Behavior still belongs in a Core contract first; Host tests prove
the wiring.

```powershell
dotnet test host/MosaicShell.Host.Tests --configuration Release
```

**Diagnosis vs proof:** `flyout.log`, screenshots, and “it crashed when I opened config” tell you _what_ broke. They do **not** replace a failing Core test before the fix.

**Logs:** every on-disk log goes through `DiagnosticLog` (Core) into `%LocalAppData%\MosaicShell\Cache\`. A log
call only queues; a background writer does the file I/O, so logging is safe on the UI thread. Debug builds record
`Debug` lines, including the flyout routing and media trace; release builds record `Info` and above unless
`MOSAICSHELL_LOG_LEVEL=debug` is set. Pass untrusted text (titles, exception messages) as the message; the writer
escapes line breaks and control characters. Log file names must be a bare `name.log`.

**Parity honesty:** do not flip `*_mvp` or `*_layout_fidelity` in Hub tests without the documented bar and proofs in [`parity/`](parity/).

---

## Where to put new code

| You are changing…                                         | Prefer                                                                                                                                                                                                     |
| --------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Colors, thickness, glass stage, dim alpha, scrollbar look | Core `*Spec` / `*Policy` + Host binder that materializes brushes/windows                                                                                                                                   |
| Module list, icons/glyphs, style ids                      | `ModuleCatalog` / `HubGlyphCatalog` / `StyleCatalog`                                                                                                                                                       |
| Armed background behavior                                 | `IModuleCapability` + factory; **platform** in `Capabilities/Platform/` (`ICapabilityContext`, `CapabilityFlyoutSession`, `MediaSessionPlatform`). See [`capability-platform.md`](capability-platform.md). |
| Overlay / config / flyout from Core                       | `IHostUiBridge`, `IFlyoutPresenter`, `FlyoutRequest`                                                                                                                                                       |
| Process-wide Win32 composition                            | `HostPlatform/Win32HostCompositionPolicy`: `Program` reads that, not Tessera SoftFrost types                                                                                                               |
| Hub page layout / ViewModels                              | Host only _after_ Core contract exists for any new magic values                                                                                                                                            |

### Good pattern (tile Z layer)

- Core: `TileZLayerPolicy` says which layer a tile starts on and which window manager state each
  layer maps to (topmost, below), not how a platform applies it.
- Tests: `TileZLayerPolicyTests` pin the start layer per module kind and keep above and below
  exclusive, so a regression fails in Core before it reaches Host.
- Host: `AvaloniaTileSurfaceHost` reads the policy and only applies the result (SetWindowPos,
  EWMH state); it does not add a parallel opinion about layering.

### Bad pattern (creates debt)

- Patch `MainWindow.axaml` with `#585B70` hard-coded while Core already defines the thumb.
- Fix a crash only in Host with no Core assertion that would fail if someone reintroduces string-to-brush binding.
- Copy Tessera SoftFrost flags into `Program.cs` instead of mapping through `Win32HostCompositionPolicy`.

---

## Style-capability rule (Tessera, and any future per-style module)

`TesseraFlyoutStyleProfile` (`TesseraFlyoutTweenTargetCatalog.ResolveProfile`) is the single source
of truth for "what does style X do". A new fact about a style (host kind, region needs, stacked
layout kind, corner radius, rest size, and so on) is a **new field on the profile**, not a new
`switch (styleId)` in another file. Full field list and the migration inventory:
[`tessera-style-profile.md`](tessera-style-profile.md).

- [ ] Does this add a `switch` / `if (styleId == …)` outside `ResolveProfile`? Add a profile field instead and make the call site a one-line accessor.
- [ ] Would two style-capability answers disagree for the same style id if someone edited only one of them? If `TesseraFlyoutStyleProfileConsistencyTests` would not fail, the tables are not unified yet.

**Bad pattern seen in practice:** `TesseraRevealHostFactory.WrapMediaFromCatalog` forced
`fullMediaWidth: double.NaN` at the call site for MaterialYou, while
`ResolveProfile(MaterialYou).MediaWidthDip` already held the real answer (60 DIP). The profile knew;
the call site forked it. Harmless only because a _third_ place hardcoded the same 60 independently.

---

## Extensibility checklist

Before merging a feature, answer yes to as many as apply:

- [ ] A second consumer (unit test or alternate Host) can get the same answer from Core alone.
- [ ] New module/style/glyph goes through a catalog, not a `switch` buried only in Host XAML.
- [ ] Capability/widget plugs into factory/registry seams (`module-sdk.md` for third-party).
- [ ] No parallel magic numbers in Host.
- [ ] Every per-style fact this change adds lives on `TesseraFlyoutStyleProfile`, not a new local switch.
- [ ] No skipped/deleted tests to force CI green.
- [ ] Scope limited, no drive-by refactors while greening one contract.

---

## Contribution checks

When contributing UI polish, glass, or tile configuration:

1. Start from Core contract + red test (see TDD rule).
2. Keep Host thin: binders, presenters, ViewModels that call Core.
3. Cite the Core type in the PR description (“Host reads `TileZLayerPolicy`”).
4. Run `dotnet test host/MosaicShell.Core.Tests` before claiming done.

If a change cannot be expressed as a Core contract, stop and redesign; that is usually a sign that Host is accumulating debt.

---

## Dead code

Code that nothing in production reaches is deleted, with its tests and its doc mentions. Three checks enforce it,
locally and in CI:

- **The build.** `.editorconfig` makes unused private members, fields, parameters, locals, assignments, usings and
  unreachable code build errors (IDE0005, IDE0035, IDE0051, IDE0052, IDE0059, IDE0060, CS0168, CS0169, CS0219, CS0414,
  CS0649, CA1812, CA1823).
- **`tools/DeadCode -- check`** (the `dead code` CI job). The compiler cannot see a public member that only tests call, so this
  tool walks the whole solution, the Windows and the portable build together. Production code is live when an entry
  point reaches it: `Main`, XAML, or the module SDK surface (`docs/module-sdk.md`). A test is live when it touches only
  live code. Everything else fails the check.
- **`tools/DeadCode -- audit`** (the same CI job). Code can be reached and still do nothing. The audit fails on a member
  nothing reads, a parameter no caller passes or the body discards, an enum member nothing uses, a flag that never
  changes, an unused constructor, and a comment or doc that names something no longer in the repo. It reports without
  failing on repeated bodies, parameters that always get one value, results every caller ignores and members only tests
  read: look at those when you touch the file.

```powershell
dotnet run --project tools/DeadCode -- check    # about half a minute; exit 1 lists file:line of each dead symbol
dotnet run --project tools/DeadCode -- remove   # deletes what the last check listed, then the usings it leaves
dotnet run --project tools/DeadCode -- audit    # about half a minute; writes every finding to .local/deadcode/audit.tsv
```

`remove` does not touch docs: grep `docs/`, `.github/docs/` and the READMEs for each removed name. Run both modes on
Windows, as CI does: they restore each build in turn and finish on the Windows restore.

When the check fails:

- **The code should be used:** wire it into production in the same PR. A contract plus its tests, with no caller, is
  not a finished feature.
- **The code is left over:** delete it, its tests and its doc mentions. A PR that removes or replaces a feature removes
  all three.
- **The code exists only for tests** (a test hook, a fake's factory, the parity ledger): add a regex to
  `tools/DeadCode/keep.txt` with a comment saying why. A kept entry still fails once no live test uses it.

When the audit fails, fix the code or the comment. If the finding is right as it is (a name from another program, a
field of an outside format, a kill switch), add it to `tools/DeadCode/audit-keep.txt` with a comment saying why. An
entry that matches nothing any more fails too.

Reflection by member name (`GetMethod("Name")`) hides a call from both checks. Call the member directly, or reach it
through a delegate, as `StyleCatalogCoverageTests` does. A test with an empty body asserts nothing: delete it.
