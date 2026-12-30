# Development rules

Short rules that apply to every change. The full guide is [`docs/development.md`](../development.md).

| Rule                                            | In one line                                                     |
| ----------------------------------------------- | --------------------------------------------------------------- |
| [Test first](tdd.md)                            | A Core contract and a failing test come before the Host change. |
| [Dependency hierarchy](dependency-hierarchy.md) | Core owns the facts; the Host reads them.                       |
| [Extensibility](extensibility.md)               | Use the seam that exists instead of a second path.              |
| [Injection and DRY](injection-and-dry.md)       | Inject what a class talks to; keep each fact in one place.      |
| [Punctuation](punctuation-standard.md)          | Plain punctuation, no em dashes, no emoji.                      |
