# Agent notes (MosaicShell)

Follow these before changing Host UI, Tessera glass, tile chrome, or capabilities:

1. [`docs/development.md`](docs/development.md), full TDD + hierarchy + extensibility guide
2. The rules that apply to every change: [`docs/rules/`](docs/rules/README.md)
3. Architecture: [`docs/architecture.md`](docs/architecture.md)
4. Capability platform API: [`docs/capability-platform.md`](docs/capability-platform.md)
5. Third-party modules: [`docs/module-sdk.md`](docs/module-sdk.md)
6. Parity honesty: [`docs/parity/README.md`](docs/parity/README.md)
7. Release follow-ups: [`docs/release-outstanding.md`](docs/release-outstanding.md)
8. Code signing (Azure Trusted Signing): [`.github/docs/release-signing.md`](.github/docs/release-signing.md)
9. Past decisions: [`docs/adr/`](docs/adr/README.md)
10. Branches, commits and checks: [`docs/git-workflow.md`](docs/git-workflow.md). It applies to every request in this repo and
    takes precedence over general workflow guidance. Ask for explicit approval before any `git push`, whatever the remote
    or branch. A push to `main` also publishes a release.

**Doc placement:** what an agent writes for its own work (plans, backlog, research, probes, scratch builds) goes in
`.local/`, which Git ignores, so nothing in the repo may link to it. Documentation that must survive a fresh clone belongs
in `docs/` or `.github/docs/`. Moving agent-written material there is a person's decision.

**Default loop:** Core contract, failing `MosaicShell.Core.Tests`, green Core, then Host reads the
contract. Do not patch Avalonia first.

**No dead code:** a contract is not done until production calls it; its tests do not count. Removing
a feature removes its contracts, tests and doc mentions too. `dotnet run --project tools/DeadCode -- check`
must pass before a PR (CI runs it). See
[`docs/development.md`](docs/development.md#dead-code).

**Store disclosures:** every PR description has a **Store disclosure** section: what changed in what MosaicShell reads,
sends, keeps or declares, or "None". Update `PRIVACY.md` in the same PR. The `dev` to `main` PR gathers them. See
[`packaging/README.md`](packaging/README.md#store-disclosures).

## Codebase Memory MCP

Use the codebase-memory knowledge graph first for code discovery, before reading files or making
changes. Tool names below are the server's own; the client adds a prefix that varies by local
registration, so never hardcode the prefixed form.

### Workflow

1. `list_projects` to discover the project identifier. Never guess it.
2. `get_architecture(project)` for structure, packages, hotspots, clusters.
3. `search_graph` for symbols, `trace_path` for call chains, `query_graph` for relational
   questions (complexity, duplicates, fan-in).
4. `get_code_snippet(qualified_name)` to read an implementation.
5. `check_index_coverage` before any negative or exhaustive claim. A clean result means no recorded
   gap, not proof of completeness.
6. `read_file` only when you need exact raw content to edit a specific line.

Fall back to grep and glob for string literals, error messages, config values, non-code files
(`*.ps1`, `*.iss`, `*.axaml`, workflow YAML), and to verify anything the graph asserted.

### Available tools

Indexing: `index_repository`, `list_projects`, `delete_project`, `index_status`,
`check_index_coverage`.

Querying: `search_graph`, `trace_path`, `detect_changes`, `query_graph`, `get_graph_schema`,
`get_code_snippet`, `get_architecture`, `search_code`, `manage_adr`, `ingest_traces`.

### Known gap in this repo's index

A small number of Core `.cs` files have symbol nodes but no `File` node, so file-level graph queries
can undercount. Symbol-level queries are unaffected. Verify file counts with a file search.

### ADR storage

`manage_adr` writes to a machine-local database that does not survive a reindex or a clone. Treat it as a cache: the
decision records are in [`docs/adr/`](docs/adr/README.md).
