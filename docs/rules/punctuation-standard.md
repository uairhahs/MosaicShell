# Prose: plain text, natural punctuation

Always use conventional punctuation and sentence structure. Do not use em dashes (`—`), en dashes used as clause breaks (`–`), double dashes (`--`), repeated punctuation, decorative symbols, or emojis in code, comments, docs, UI copy, commits, or pull requests.

## Prefer

- Periods, commas, semicolons, colons, parentheses
- Short connectives: `and`, `or`, `but`, `so`, `with`, `not`
- Plain ASCII hyphens only inside compounds (`re-arm`, `thread-pool`) or ranges written as `A to B` / `0..1`

## Examples

```text
Bad:  Host reads Core — never invent parallel truth.
Good: Host reads Core; never invent parallel truth.
Good: Host reads Core and never invents parallel truth.

Bad:  **Contract** — add a Spec in Core.
Good: **Contract**: add a Spec in Core.

Bad:  Build succeeded ✅
Good: Build succeeded.
```

## Scope

Applies to new and edited prose everywhere in this repo, including Hub strings and XML doc comments. Do not introduce decorative symbols or emoji status markers.
