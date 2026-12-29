# Git workflow

For contributors and their coding agents. Start with [`CONTRIBUTING.md`](../CONTRIBUTING.md).

## Branches

- Work on a branch from `dev`, named for its topic: `feat/<topic>`, `fix/<topic>` or `chore/<topic>`.
- Open pull requests against `dev`. They are squash-merged.
- `main` is the release branch. It is only reached by a pull request from `dev`.

## Pushing to main publishes a release

`.github/workflows/release.yml` runs on every push to `main`: it tests, builds the packages and creates a GitHub release
tagged `yyyy.M.d-b<run number>`. **A docs-only merge to `main` releases too**, so leave those on `dev` until the next one.

## Commits

- Subject: imperative, sentence case, no trailing period, about 50 to 70 characters.
  Good: `Keep only this machine's native libraries in a build`. No `fix:` or `feat:` prefix.
- Body: `-` bullets that say what changed and why, naming the types that matter.
- No attribution trailers or "generated with" footers.
- Avoid subjects such as `working state` or `bulk refactor`: nobody can bisect them.

Split larger work so each commit builds and passes its tests on its own, in dependency order: the Core contract, the Core
code that uses it, then the Host. This is the order of the [test-first loop](rules/tdd.md) anyway.

## Before a pull request

1. `dotnet test host/MosaicShell.Core.Tests` and `dotnet test host/MosaicShell.Host.Tests --configuration Release` pass.
2. `dotnet build host/MosaicShell.sln` has no warnings.
3. `dotnet run --project tools/DeadCode -- check` and `-- audit` pass. See [Dead code](development.md#dead-code).
4. `trunk check` is clean.
5. Nothing private is in the diff: secrets, computer names, or paths with a user name in them.
6. The description has a [Store disclosure](../packaging/README.md#store-disclosures).

## For coding agents

Ask the person you work for before:

- any `git push`, whatever the remote or branch
- `git reset --hard`, `git checkout -- <path>` or `git clean` in a tree with changes
- rebasing or amending what is already pushed
- deleting a branch or tag

Never force-push a shared branch, bypass hooks with `--no-verify`, or commit `bin/`, `obj/` or a local index.

## Line endings

`.gitattributes` decides. Source and project files (`.cs`, `.csproj`, `.axaml`, `.ps1`) are LF in the index and CRLF in the
working tree; `.md`, `.json`, `.yml` and `.py` are LF in both. If a whole file shows as changed, review it with
`git diff --ignore-cr-at-eol` and renormalise it in a commit of its own.
