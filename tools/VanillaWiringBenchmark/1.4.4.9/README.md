# Vanilla Wiring Benchmark — stable one-off build (0.2.0)

Temporary source build for Terraria 1.4.4.9 / stable tModLoader. Version remains 0.2.0. Do not publish as a new release or overwrite the dev source archive. Original WireWarp v0.1.0 remains untouched. No campfire detour is installed: 1.4.4.9 supplies its native historical mechanics. `/vb campfire legacy` explains this instead of applying an override.

## Install

1. Back up your local world and any .twld. Use a copy actually loadable by stable 1.4.4.9; do not overwrite a newer-version world. Preserve an untouched initial copy. Close the game and backend before replacing the source.
2. Copy `VanillaWiringBenchmark` into the stable tModLoader `ModSources` directory (normally `Documents/My Games/Terraria/tModLoader/ModSources`, not `tModLoader-dev`). Disable the dev benchmark build, replace its source if present, and Build + Reload. Both icons are included.
3. Disable all other mods for the native run. Stop all clocks, timers, and automatic inputs. Visit all transmutation modules to initialize tile framing before starting each run. Avoid saving changes to the baseline.

## Native reference and original WireWarp comparison

Use the same stable game build, local initial world, switch, and output region in both environments. The commands below use the previously identified miniature 16x16 display coordinates; confirm these in your current world first.

1. With WireWarp disabled, `/vb pulse 70 338 1`. Wait for the completed record, and verify the displayed frame is correct. Choose an input that actually changes the display (if the first frame is blank, select a known changing transition and preserve its initial state). `/vb pulse` measures the native synchronous call; `/vb arm` is also available for manual native tests.
2. While that correct resulting frame is visible, `/vb capture 73 339 16 16`. This stores the exact output tile type/active/frame/actuation fingerprint in `Worlds/Vanilla-Wiring-Benchmarks/expected-output.json`. Do not capture ordinary block regions with variable cosmetic frames. The file can be shared across saved copies in the same Worlds directory. Keep it with the results.
3. Restore the untouched **pre-activation** copy of the world, still in native mode. Initialize the same sections. Run `/vb measure 70 338` to establish an output-observation baseline. It schedules one real input five seconds later and records input-call latency plus the elapsed time until the output rectangle first matches the captured state, with two subsequent update checks for stability. Verify the result visually. Restore the same starting state again for each trial.
4. Enable the unchanged original WireWarp v0.1.0 (and only the benchmark mod alongside it), start its original `macha serve` backend and load the same backup. Ensure it is connected/running. Visit all driver sections before the activation. Run the exact same `/vb measure 70 338`. Do not use `/vb pulse` or `/vb arm` in this environment: those are native-only.
5. Send the native and original output measurement folders, the initial `/vb pulse` session, and `expected-output.json`. If desired, repeat 3–5 times from identical starting state. If the output differs, stop and investigate instead of timing unequal work.

For the full 116×65 RGB display, capture `/vb capture X Y 116 65` (replace X/Y with the top-left output tile; 7,540 tiles), then restore the starting world and run `/vb measure 141 2272` if that is the input switch. The 120×66 display also fits (7,920 tiles). Keep separate references for each game build and display.

## Commands

- `/vb pulse x y [count]`: native-only scheduled timing (1–5 events). `/vb arm [x y]`: native-only manual timing.
- `/vb capture x y width height`: native-only capture of expected output state (up to 16,384 tiles). Replaces the existing reference file. Coordinates are tile coordinates, not screen pixels.
- `/vb measure x y`: one scheduled activation with the actual enabled engine (native or WireWarp alone). Requires a saved expected-output fingerprint and an initially different output. `/vb status`: status. `/vb cancel`: cancel between updates. `/vb campfire`: report native mechanics. `/vb help`: commands.

## Results and limitations

All results are in `Vanilla-Wiring-Benchmarks` next to the loaded WLD. Native call sessions use existing `session.json` and `events.jsonl`; the included Summarize.cmd/Python tests are unchanged and support older dev journals. Output comparison sessions have `session.json` and `output-events.jsonl`. Send these raw files (the native-only summarizer does not process output-observation sessions). The session logs actual mod versions and saved world hashes; these do not establish equal live state. Use identical saved starting states and consistent framing.

`input_call_ms` is not a completion measurement for asynchronous accelerators. `observed_output_ms` is the first observed match of the selected output rectangle in a sequence of three matching observations, including fingerprint-check cost and potentially up to a game update of observation delay. `confirmed_ms` is the later confirmation time. It does not prove all backend work has drained or every internal circuit state is equal; visual and circuit verification are still required. This is a practical output-latency benchmark, not a backend throughput or FPS test. Do not compare these times to backend-only numbers. An output match before the input is rejected, and failure to match within 60 seconds after return is marked incomplete. A native call can still block the game indefinitely; the durable start record is written before it executes and a crash is not a completed result.

The stable API references are https://docs.tmodloader.net/docs/stable/class_wiring.html and https://docs.tmodloader.net/docs/stable/class_mod_system.html . This probe observes game output without depending on WireWarp internals. Native tModLoader compilation/live validation are pending. No WireWarp code, binaries, worlds, or private logs are included. GPL-3.0-only.
