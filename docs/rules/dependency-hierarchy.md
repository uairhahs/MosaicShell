# Dependency hierarchy

```text
Tiles/{Id}/          install stubs only (manifest + README)
MosaicShell.Core     contracts, policies, catalogs, services, capabilities
MosaicShell.Core.Tests  asserts Core (parity gates live here)
MosaicShell.Host     Avalonia UI that *reads* Core, never invents parallel truth
Mosaicist            install CLI; depends on Core, not Host UI
```

## Allowed directions

- Host to Core: allowed.
- Mosaicist to Core: allowed.
- Core to Host: never. No Avalonia types in Core.
- Host hardcoding values that already exist as Core `*Spec` / `*Policy` / `*Catalog`: never.

See [Capability platform](../capability-platform.md) for full layer design.

## Where truth lives

| Kind of truth             | Put it in Core as                            | Host does                                      |
| ------------------------- | -------------------------------------------- | ---------------------------------------------- |
| Alphas, sizes, hex, flags | `*Spec` / `*Policy` constants + pure helpers | Bind/read; materialize brushes/windows         |
| Module metadata / glyphs  | `*Catalog`                                   | Map to UI types (`MaterialIconKind`, etc.)     |
| Capability behavior       | `IModuleCapability` + builders               | Present via bridges (`IHostUiBridge`, flyouts) |
| Win32 composition hints   | `HostPlatform/*Policy`                       | `Program` / window setup reads policy only     |

## Anti-patterns (tech debt)

- Magic numbers duplicated in Host `axaml`/`cs` while Core already has the constant.
- Binding a Core **string hex** onto Avalonia `IBrush` / `Fill` via `x:Static`: Core exposes the colour as a value; Host builds the brush.
- `Program` or Host importing module SoftFrost types when a neutral `HostPlatform` policy exists.
- Growing `MainViewModel` / `App.axaml` with one-off policy instead of a named Core contract + test.
