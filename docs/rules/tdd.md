# TDD on MosaicShell

Always develop **red, green, refactor**. Do not patch Host/UI from logs or screenshots without a failing test first.

Full guide: [`docs/development.md`](../development.md). See also [dependency hierarchy](dependency-hierarchy.md) and [extensibility](extensibility.md).

## How this repo encodes TDD

1. **Write/extend a Core contract** under `host/MosaicShell.Core` (policy, factory, `*Spec`).
2. **Add a failing test** in `host/MosaicShell.Core.Tests` that asserts the contract.
3. **Run tests**: confirm red.
4. **Implement** the minimal Core + Host change to go green.
5. **Refactor** only while green.

Examples: `TesseraFocusDimPolicy` + `TesseraFocusDimPolicyTests`, `TileZLayerPolicy` + `TileZLayerPolicyTests`.

## Rules of thumb

- Prefer **policy/spec constants and pure helpers** in Core over Avalonia UI tests.
- Host must **read those contracts**: do not hardcode parallel magic numbers in Host.
- Every public Core `*Spec` / `*Policy` member that gates real Host behavior needs a dedicated test, or an assertion in an existing one that would fail if the member changed. A `const bool` referenced nowhere but its own doc comment enforces nothing: delete it, or wire it into the behavior it claims to gate.
- Screenshot / `flyout.log` diagnoses the bug; the **failing test** is still required before the fix.
- Do not mark Hub parity `*_mvp` true without the documented bar in [`docs/parity`](../parity/README.md).
- No drive-by refactors while making a test green.

## Anti-patterns

- Implementing Host paint/Z-order workarounds with no Core test.
- Deleting or skipping tests to make CI green.
- Adding a `public const bool` / `public static` policy flag with no call site and no test: it reads as a contract but enforces nothing.
- "Fix it in the window first, add a test later."
