# Dependency injection and DRY

## Inject

- A class gets what it talks to through its constructor: services, clocks (`TimeProvider`), the desktop's state, sinks.
  `HostServices` is where the Host's services are made; pass on the interface a class needs, not the whole of it.
- No new static service locators or static mutable state. Pure helpers, policies and constants stay static.
- If a test would need the real clock, desktop or disk to steer a class, something is missing from its constructor.
- When an existing static is in the way, inject at the new seam; do not rewrite unrelated callers.

## Do not repeat

- Before writing a helper, layout or policy, look for the one that does it. Extend or extract it instead of copying.
- Two modules needing the same behaviour share one type (a base view, a Core policy); the second use is the time to extract.
- Values live once, in Core (see [dependency hierarchy](dependency-hierarchy.md)).
- Code that only looks alike but changes for different reasons may stay apart.
