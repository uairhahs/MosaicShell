# ADR-0002: Flyout structure key and lifecycle

- Status: Partly implemented. The structure key and the resolver are in use as described below; the lifecycle machine
  was written, never wired in, and removed as dead code.
- Date: 2026-10-10, status updated 2026-12-29
- Applies to: `host/MosaicShell.Core/Modules/Tessera/`, `host/MosaicShell.Core/Capabilities/Platform/`,
  `host/MosaicShell.Host/Capabilities/`

Findings F02 and F04, which the code's trace output names, are the two defects described under Context and in the
second resolver decision.

## Context

A flyout window is built from a request and then patched in place on later requests. A patch that skips a rebuild when
the media strip appears or disappears, then stores the new request, leaves the window describing a structure its content
does not have, while region, reveal and motion read the stored request. In stacked mode the panels could disagree with
each other in the same way (F02).

A request that arrived while a flyout was on its way out was applied to it and then lost when it disappeared (F04).

The single-window and stacked paths also decided differently, with no one place that answered "may this request be a
patch".

## Decision: a structure key

`FlyoutStructureKey` holds what a built flyout was made from: kind, style, scale, whether it shows media, topology,
material, accent, where the artwork is and whether progress shows. It is built from a `FlyoutRequest` and a topology. A
request may be applied as a patch only when its key equals the key the content was built with (`CanPatch`); otherwise the
content is rebuilt.

Deliberately not in the key: values that change on every tick (volume, muted, titles, playing, lock state), `Ani`,
`AutoDismissMs`, monitor and pads. They travel on the request and never force a rebuild.

Spellings the readers already treat alike do not split the key: style and kind are compared case-insensitively, the style
through `StyleIds.Normalize`.

## Decision: one resolver

`FlyoutResolver.Resolve` answers "what does the presenter do with this request". It keeps the order of the older
`FlyoutIngressPolicy` and adds two decisions that one could not give:

- `RebuildStructure`: same kind and style, different structure. A patch is never chosen for it (F02).
- `ReviveDuringExit`: a request while the flyout is exiting and the structure holds (F04).

A table test over every state proves the two resolvers agree everywhere except in those two cases.

## Where it stands

- The stacked path asks the structure key before it patches or revives its panels.
- The single-window path goes through `FlyoutPipelineSwitch`. By default the older policy decides, and the new resolver
  runs beside it so each disagreement is written to `flyout.log`. Set `MOSAICSHELL_FLYOUT_PIPELINE=next` to let the new
  resolver decide, or `legacy` to leave it out.
- The Host has no way yet to revive a flyout in the middle of its exit, so `ReviveDuringExit` runs as a rebuild in place.

## Consequences

- A change of material or layout is a rebuild instead of silent drift.
- Adding a structural input means adding it to the key and to its table test. A payload key the builders read but the key
  omits is a defect: a moved album cover, for example, would not show until the next song.

## Open

- Making the new resolver the default, after a pass on a real desktop, and removing the older policy.
- One owner for a flyout's phase, so that a request during an exit fades back in from the opacity the window has.
