# Campfire compatibility

Native campfire mechanics are intentionally the default. Only opt into legacy mode for a local backup world whose design depends on Terraria 1.4.4.9 campfire transmutation. Before the first wiring activation (including timers or clocks), enter:

```text
/ww campfire legacy
/ww status
```

Expect `campfire=legacy-1.4.4.9`. The setting resets when the world is reopened. `CampfireMode.TrySetLegacy` refuses a change after a campfire activation; reload a clean backup if you selected the wrong mode. Do not continue with potentially altered tiles after a crash. Initialize any frame-reference blocks by visiting the relevant world sections first.

## Observed failure (2026-12-03)

In the historical large transmutation fixture, activating a switch without legacy mode caused a crash. The supplied native log reports `Stack overflow.` and a repeating sequence of `Terraria.WorldGen.Check3x2`, `Check3x3`, `TileFrameImportant`, and `TileFrame`. At the bottom of the call stack, `Wiring.ToggleCampFire` calls `ValidateTileSquareIsActiveAndOfType`, then `KillTile` and `SquareTileFrame`; the caller is `WireWarp.Frontend.tModLoader.IO.FastDeviceOutput.Campfires`, via `Runtime.ApplyDeviceRuns`, `Runtime.Tick`, and `WireWarpSystem.PostUpdateEverything`.

This establishes the immediate failing path: installed native campfire validation and recursive furniture framing. It is consistent with a deliberately mixed-tile transmutation footprint that modern Terraria rejects. It does not independently establish the exact tile that first failed validation, whether native Terraria alone reproduces the same crash, or whether all modern worlds are affected. Legacy mode is the supported workaround for the historical design, not a demonstrated general crash fix. The original raw log is private and not distributed.

## Implementation and follow-up

`WireWarp/IO/FastDeviceOutput.cs` dispatches native campfires to the installed `Wiring.ToggleCampFire`; only the opt-in historical Campfire tile uses `CampfireMode.ToggleLegacyFast`. The reference output handler also respects legacy selection. The legacy path preserves the historical 3×2 mixed-tile footprint and ±36 frame shift, with world bounds checks. Native behavior, defaults and execution code are unchanged in this release. Do not globally force legacy semantics or suppress tile validation; that would change ordinary modern worlds. A future fix should use a minimal backed-up fixture and compare standalone native wiring and both WireWarp frontend modes, with exact game versions and output state captured. Do not repeatedly trigger the known crashing large fixture just to reproduce it.
