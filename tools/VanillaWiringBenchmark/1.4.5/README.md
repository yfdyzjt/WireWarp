# Vanilla Wiring Benchmark — 0.2.0

Independent measurement mod for tModLoader. It does **not** require WireWarp, replace Terraria's wiring algorithms, or modify WireWarp V4.2/V4.3. It hooks the same `Wiring.HitSwitch(int,int)` entry point as WireWarp and times the original synchronous native call on the game thread. Native mode (default) forwards wiring and campfire calls unchanged. Optional legacy campfire mode changes only unforced wire-driven vanilla campfire toggles; native wire traversal and gate evaluation remain in use. It does not hook each wire.

## First run (Windows, matching tModLoader-dev installation)

1. Close Terraria and the WireWarp backend. Make a disposable local copy of your benchmark `.wld` and corresponding `.twld` if present. Keep an untouched copy to restore before testing another engine. Do not use cloud saves.
2. Extract this archive. Copy **VanillaWiringBenchmark** into `%USERPROFILE%\Documents\My Games\Terraria\tModLoader-dev\ModSources` (or your actual ModSources path).
3. Open the same tModLoader build you use for WireWarp. Disable WireWarp and all other gameplay mods; only this benchmark mod and tModLoader's built-in loader should remain enabled. In Develop Mods, Build + Reload the benchmark mod. Verify the original wiring engine is active. No Zig, backend setup or WireWarp commands are needed.
4. Open a small disposable circuit first. Type `/vb arm`, close chat and click one wired switch or lever. Verify an event is reported and exported. This is the installation smoke test.
5. Open the large benchmark backup, stop all clocks/timers and automatic inputs, and ensure the circuit is idle. Use the same initial state and same physical input when comparing engines. Turn off autosave for the controlled session if possible; do not save over the untouched baseline. Avoid other activity during measurement.
6. Type `/vb arm`, close chat, and activate the **one** switch/lever that normally advances a frame. Do not turn on a running clock. The next eligible switch/lever activation is timed, including native traversal, gate evaluation and synchronous effects until the native call returns. The result prints the tile coordinates and elapsed time. The game may appear frozen for several minutes; the benchmark cannot interrupt a native call safely. Avoid force-closing while it is processing.
7. If it completes, send the entire session folder. For stronger results, repeat three independent trials from the same untouched starting state. One completed event is useful preliminary evidence; do not infer a statistical median from a single sample.

### Commands

| Command | Function |
|---|---|
| `/vb arm` | Record the next wired vanilla switch or lever (one event). |
| `/vb arm x y` | Record only the specified tile activation. |
| `/vb pulse x y` | Invoke that native switch/lever once after a five-second delay. |
| `/vb pulse x y 3` | Invoke three sequential native activations, with at least five seconds between completed calls. Use only if repeating the input is safe; states can change. Maximum five. |
| `/vb campfire` | Show campfire mode and per-world counters. |
| `/vb campfire native` | Use modern native campfire mechanics (default). |
| `/vb campfire legacy` | Opt into historical campfire frame shifts before benchmarking. |
| `/vb capture x y w h` | Capture the expected native output rectangle (up to 16,384 tiles). |
| `/vb measure x y` | Measure one input until the captured output is observed, with native wiring or WireWarp. |
| `/vb status` | Show status, campfire mode, and output location. |
| `/vb cancel` | Cancel an armed or scheduled event between calls; cannot interrupt Terraria while frozen. |
| `/vb help` | Help. |

`x y` are **tile** coordinates, not pixels or backend port IDs. The tool intentionally accepts only active wired native switches (136) and levers (132). Select the actual tile you click. Timer, pressure plate, sensor, trap, arbitrary wire and multiplayer benchmarking are not implemented. If your circuit lacks an appropriate manual switch, don't add one to the baseline without recording the change; tell us which input is used instead.

The automatic command calls `Wiring.HitSwitch` once on the main thread after a delay. It does not spawn a wiring worker, change simulation state except through the native call, or fake completion. Manual arming simply observes the real call. The stopwatch interval does not include writing the journal, preparing the session, hashing the saved file or the scheduled delay. A nested HitSwitch is included in its enclosing native call, not counted as a separate sample. Other loaded mods are rejected to avoid inadvertently measuring an accelerated or modified wiring engine.

## Legacy campfire compatibility (optional)

Load a fresh local backup with all other mods disabled, stop clocks, and enter `/vb campfire legacy` before any benchmark or wired campfire activation. Verify `/vb campfire`, then run `/vb pulse 70 338 1` for the supplied smaller display (confirm the coordinates in your own copy), or use your own switch coordinates. Mode resets to native on every world load and is locked once a benchmark is started or any unforced wired campfire call has occurred. Reload an untouched backup to compare modes. Do not save over the baseline.

The opt-in implementation uses the same signed frame-origin and +/-36 vertical frame changes as WireWarp's historical campfire compatibility mode. It intentionally allows mixed tile types within the 3x2 footprint, bounds-checks the footprint, avoids tile reframing/validation, and retains native `Wiring.SkipWire` handling for multi-tile deduplication. Only unforced wire-driven vanilla campfire calls in single-player are eligible. Forced-state calls, direct manual campfire toggles and other tiles retain native behavior. This is not a complete restoration of Terraria 1.4.4.9 or an accelerated wiring engine. Native mode also counts eligible campfire calls, adding a small measurement overhead. WireWarp remains disabled.

Legacy-mode results must be labeled **native wiring + legacy campfire compatibility**, not untouched vanilla. Compare legacy-mode measurements with WireWarp using `/ww campfire legacy` only if final circuit behavior and work match. A long freeze is not proof that the campfire routine is responsible. Completed/failed event records include the number of eligible wired campfire calls, successful legacy toggles, and bounds rejections during the timed call. A zero count means the hook observed no eligible calls; incomplete runs do not have final counters. Do not treat a bounds-rejected event as an equivalent completed workload without inspection.

## Results

Results are in `Worlds/Vanilla-Wiring-Benchmarks/<timestamp>-<unique-id>/` next to the local WLD (not in the source directory):

- `session.json` — methodology, requested count, world dimensions, saved WLD/TWLD SHA-256, loaded mods, environment, selected campfire mechanics and timing source. Hashes identify **saved files**, not the live in-memory state; restore identical copies and document any edits.
- `events.jsonl` — durable started record written before each event, completed/failed record after it returns, and cancellation records. Reports switch coordinates, type, before/after frames and wire flags; native wall time; per-event campfire mode and counts (v0.2.0); optional game process CPU time; process managed-allocation and GC deltas. CPU/GC measurements are whole-process diagnostics, not isolated wiring counters.
- `events.csv`, `summary.json` — generated by `Summarize.cmd` (Python 3.12 on PATH). Drag the individual session folder onto the script, or run `Summarize.cmd "<session folder>" /nopause`. Summarize after the run has ended. The raw journal is retained. A started record without a terminal record is incomplete, never a successful timing. A damaged final line is reported and ignored. Median/min/max are grouped by exact tile coordinates. Do not pool trials of different initial circuit states just because their coordinates match.

No backend output counts, logic-gate-check counts, GPU presentation counters or FPS are invented. A 180-second call blocks the game-thread wiring routine for 180 seconds; it is not a measurement of continuous FPS or all future effects. Deferred timers, delayed mechanics, subsequent game updates and rendering are outside the measured interval. A frame transition is only equivalent to one measured input if that input actually causes the complete transition synchronously. The user's approximate three-minute observation is context, not recorded benchmark data.

## Fair comparison with WireWarp

The `/vb arm` and `/vb pulse` commands establish the native baseline only. `/vb measure` supports native wiring or WireWarp alone. For an end-to-end comparison with original WireWarp v0.1.0 and V4.2/V4.3, use the same exact saved starting state, tModLoader version, input coordinates, clock settings and mechanics, then measure until the corresponding outputs are fully applied, including asynchronous IPC. Timing `HitSwitch` alone in an accelerated environment would usually measure submission rather than completion and is not valid. Do not divide this native latency by an existing backend-only benchmark. Do not mix current native campfires with legacy-mode results. Use matching legacy mode on both engines if needed, verify equivalent physical outcomes, and report native and compatibility-mode results separately. Use direct observation and state checks to verify equivalent resulting work before claiming speedups. For continuous workloads, a separate fixed-count completion and gameplay responsiveness harness is required.

## Output-completion comparison (1.4.5+)

1. Disable WireWarp and other mods. Load a disposable backup, stop automatic inputs, initialize frame reference blocks, and select `/vb campfire legacy` if the circuit requires historical campfires (otherwise use native). Activate the input once with `/vb pulse 141 2272 1` (confirm coordinates). After the correct changed frame is visible, `/vb capture X Y 116 65` (replace X/Y with the actual top-left pixel coordinates). The limit is 16,384 tiles; both 116×65 and 120×66 fit. The reference is stored as `expected-output.json` next to the benchmark session folders, not in the WLD.
2. Restore the untouched pre-activation world and the same campfire mode. Initialize all sections and run `/vb measure 141 2272`. This schedules one activation, rejecting an output that already matches the reference.
3. Restore again, enable only WireWarp and the benchmark, connect its backend and configure matching mechanics using WireWarp's own `/ww campfire legacy` if needed (or native). The benchmark campfire override must remain disabled while WireWarp is enabled. Verify actual WireWarp mode using `/ww status`. Run the same `/vb measure 141 2272` command.
4. Send both output session folders and `expected-output.json` along with the native pulse log. Keep references separate for each game build and display. `observed_output_ms` includes polling and hashing delay; two subsequent matching observations confirm the first match. It does not guarantee internal backend drain. `input_call_ms` is submission/call latency, not accelerated completion. The existing 60-second post-return timeout marks unmatched output incomplete; a synchronous blocked call cannot be interrupted. `Summarize.cmd` remains native-journal-only; send raw `output-events.jsonl` for output comparison.

## Validation status

Source uses the `On_Wiring.HitSwitch`, `ModSystem.PostUpdateEverything` and `ModSystem.OnWorldUnload` APIs used in the existing WireWarp frontend. The native call is forwarded unchanged in native mode; legacy mode is a per-world opt-in device override. The ToggleCampFire signature and SkipWire API were checked against tModLoader documentation, but the new hook and physical behavior still need live testing. Ten standard-library Python journal tests pass (`python tools/test_summarize.py`). The added output-observation harness has not been live-tested in this game build. This source has not been compiled against your tModLoader-dev build in the authoring environment; Build + Reload and the small-circuit smoke test are required before using a large circuit. No proprietary game source, WLD/TWLD files, binaries or personal benchmark logs are included.

API references: https://docs.tmodloader.net/docs/stable/class_wiring.html and https://docs.tmodloader.net/docs/preview/class_mod_system.html .

License: GPL-3.0-only. Standalone benchmark utility; WireWarp is not bundled. Legacy frame transform adapted from WireWarp V4.3 CampfireMode (yfdyzjt, RussDev7).
