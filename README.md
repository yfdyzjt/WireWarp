# WireWarp — AOT V0.4.2

**V0.4.2 · Windows source release · AOT V4.1 · mod version 0.4.2**

Consolidated from the tested V0.4.2 execution engine, with automatic active-world selection as a startup-only improvement. This snapshot is prepared for `development/aot` and maintainer review; see the [release gates](docs/RELEASE-CHECKLIST.md) for remaining scope and rights checks.

WireWarp accelerates Terraria wiring using a tModLoader C# frontend and a graph-specialized Zig backend (macha). Original project by [yfdyzjt](https://github.com/yfdyzjt/WireWarp). Licensed under [GPL-3.0-only](LICENSE), subject to the remaining [attribution and rights review](ATTRIBUTION.md).

The AOT work targets general wiring and logic execution: graph-specific wire plans, packed logic-gate evaluation, ordered wave-local continuations, reduced frontend dispatch overhead and compact lossless IPC. It is not restricted to a particular circuit application. Validation combines independent synthetic chain, fanout, hybrid and mixed workloads, gate and scheduler parity tests, device/transport tests, and live-world acceptance. Performance depends on circuit topology and output workload; reference execution remains available for diagnosis.

![Mixed-input backend benchmark](docs/assets/backend-performance.svg)

The backend chart uses semver-style development milestone labels (v0.2.0–v0.4.1); Baseline means WireWarp’s internal generic execution mode, not unmodded Terraria or the original standalone mod. Actual backend mode names are unchanged.

![In-game wiring performance](docs/assets/wiring-performance.svg)

Best observed single-activation timings on a large circuit; the same fastest-successful-run rule is used for every engine. All three accelerated runs matched the expected output. The historical best observed 0.4.2 sample was 1,758.52× relative to Vanilla and 2.621× relative to the original WireWarp sample; these are not measurements of the consolidated startup code. Repeated measurements vary substantially; this is not a controlled release ranking. See [benchmark methodology and full results](docs/WIRING-BENCHMARK.md). Optional [standalone benchmarking tools](tools/VanillaWiringBenchmark/README.md) and [JunctionProbe developer diagnostics](tools/JunctionProbe/README.md) are included; neither is required to run WireWarp.

## Quick start (Windows)

### Requirements
- Terraria and compatible tModLoader (the development build used in testing; exact supported version range is still being verified).
- [Python 3.12](https://www.python.org/downloads/) and [Zig 0.16.0](https://ziglang.org/download/) on PATH. Open a new CMD window and check `python --version` and `zig version` if needed.
- A **local backup copy of your world**, not a Steam Cloud world. WireWarp intercepts wiring input; use backed-up worlds because universal vanilla equivalence has not been established.

### First time / new or changed world
1. Download and extract the entire WireWarp source package. Copy its `WireWarp` folder into your active tModLoader `ModSources` directory. In tModLoader, open Workshop → Develop Mods and choose **Build + Reload** for WireWarp.
2. Open your local test world. WireWarp exports the wiring graph and waits for a backend connection. Leave Terraria waiting.
3. In the extracted `macha` folder, double-click **`Setup.cmd`**. Setup detects the waiting local world automatically. If an active-world ticket is unavailable, select the correct export or enter its path manually. Setup checks the graph, finds or calibrates its optimization profile, builds V4.1 and connects automatically. Leave the backend console open while playing.

### Returning to the same unchanged world
1. Open your world in tModLoader and wait for WireWarp.
2. Double-click **`macha/Launch.cmd`**. The previous backend is reused without recompiling. Python is required for the launcher; Zig is not required for reuse.

That's it. The frontend starts in **fast** mode; tracing, capture and profiling are off. Native campfires are the default. No benchmark or chat command is necessary for normal use. Run Setup again when the exported graph changes, including some changes to saved tile/device state even if wiring connectivity is unchanged, when switching graphs, or when updating the backend. If Setup failed, fix the error and rerun it rather than launching a stale binary.

Setup first checks a temporary process-bound active-world ticket. It rejects multiple active worlds, stale process identities and changes to the world-load ticket during a build. With no valid ticket, Setup searches the usual `Documents/My Games/Terraria/tModLoader/Worlds` and `tModLoader-dev/Worlds` directories. Only complete `.wwir`/`.wwio` pairs are listed. For a custom save location choose **P** and enter the path to your `.wwir` export or its prefix. Select the exact world currently waiting; old exports can still appear in the list. The backend independently checks the loaded graph SHA-256 against the compiled one. If they differ, it warns and uses generic execution. Exit and run Setup for the correct graph; never bypass this guard. A Unicode filename may look garbled in some Windows console encodings even when the correct file opens. Check the actual mode and matching digests.

> **Legacy campfire compatibility — important:** If your world uses campfire-based transmutation designed for Terraria 1.4.4.9, run `/ww campfire legacy` immediately after entering the world and before activating any wiring (including automatic clocks). Confirm `campfire=legacy-1.4.4.9` with `/ww status`. The setting resets on each world load and cannot be changed after the first campfire activation. Native mechanics remain the default for ordinary modern worlds. In a historical transmutation-heavy world, native campfire validation caused recursive furniture framing and a stack overflow. Use local backups and do not activate that design in native mode. See [compatibility notes](docs/CAMPFIRE-COMPATIBILITY.md).

## Optional commands and troubleshooting

- `/ww status` displays the actual backend and frontend modes. Expect `backend=v4.1`, `frontend=fast`, `ipc=compact16-supported` with the recommended setup. AOT is active only if the backend reports the intended specialized mode and matching graph hashes.
- `/ww frontend reference` selects the diagnostic baseline; `/ww frontend fast` restores acceleration. The fast default is restored on the next world startup.
- `/ww campfire legacy` is only for old 1.4.4.9 campfire transmutation designs, before their first activation. Do not use this for ordinary modern worlds.
- If the backend cannot connect, open the world first and retry. If the console says `backend execution: generic`, rebuild with Setup for the actual export. A normal world exit closes the backend with exit code 0.
- Close Terraria and stop the backend before editing or replacing the mod source. Setup is intended to run while the **new** world waits, with no previous backend active.

## Advanced builds and validation

See [validation](docs/VALIDATION.md) and [backend instructions](macha/README.md). Ordinary users do not need `Validate.cmd`, `InitializeAOT.cmd`, `BenchmarkV042.cmd` or `BenchmarkRGB.cmd`. The fixed-port benchmark scripts (`InitializeAOT.cmd` and `BenchmarkRGB.cmd`) assume the historical benchmark graph (fixed input IDs 2, 3, 8 and 9); they are not general setup scripts.

From `macha`, developers can set `WWORLD` to the exact exported prefix (no extension) and run:

```bat
set "WWORLD=%USERPROFILE%\Documents\My Games\Terraria\tModLoader-dev\Worlds\MyWorld"
call BuildV042.cmd v4.1 /nopause && zig-out\bin\macha.exe serve
```

`BuildV042.cmd` without arguments opens the backend menu; explicit `generic`, `v3.5`, `v4.0`, `v4.1` remain supported. `generic` deliberately clears AOT. `BuildV042.cmd /nopause` without a mode fails without changing the build; `BuildV042.cmd --help /nopause` displays usage. `Setup.cmd /nopause` uses the active world, an explicit matching `WWORLD`, or exactly one discovered pair and never prompts; `Launch.cmd /nopause` launches an existing backend. Both return the backend's exit code after connection, or a nonzero error if setup/launch fails.

For regression testing (with Terraria closed), use `Validate.cmd` (RC1/RC2/RC3 aliases retained), which also requires the .NET 8 SDK. It resets to generic; use Setup again afterward. All standalone test projects must remain adjacent to `macha`. Graph-neutral calibration samples up to 16 evenly spaced inputs twice; matching profiles are cached by SHA-256. For custom calibration see [benchmarks](docs/BENCHMARKS.md).

## Performance

The figures below use a historical large, clock-driven circuit with 17 inputs, 1,316 outputs, 451,463 logical lamps and 327,611 gates as the real-world stress fixture, alongside synthetic fixtures. A separate circuit with 18,404 inputs, 37,193 outputs, 225,152 lamps and 92,657 gates was successfully specialized and connected in V4.1 during V0.4.2 acceptance. That second circuit demonstrates broader functional compatibility, not a measured speedup. The upstream computer project has not yet been benchmarked.

![Live AOT benchmark](docs/assets/gameplay-performance.svg)

![Hot ports and synthetic workloads](docs/assets/workload-performance.svg)

![Backend phase profile](docs/assets/backend-stages.svg)

![Gameplay bottleneck](docs/assets/gameplay-budget.svg)

The validated mixed-input circuit benchmark measured **6.584× backend acceleration** and **84.81% less backend execution time** (generic versus V4.1 AOT, ratio of medians over seven rounds). The V0.4.2 accelerated baseline measured 53.02/30.70 draw-callback Hz at nominal 60/120 Hz workloads. These are workload-specific historical measurements, not universal speedups or fresh measurements of the final startup code. See [benchmark data and methodology](docs/BENCHMARKS.md) for session provenance and earlier results.

![Execution architecture](docs/assets/architecture.svg)

![Optimization milestones](docs/assets/optimization-milestones.svg)

## Compatibility and development

Reference-simulator parity is not a universal proof of vanilla equivalence. The historical large-circuit workload is frontend-bound at 120 Hz. Draw callbacks are an FPS proxy, not GPU presentation or actual input clock frequency. Multiplayer and all device/version combinations have not been established. Use backups, retain reference execution for diagnostics, and report unsupported behavior.

Source only; no private worlds, logs, game source, cached profiles or graph-specific generated source. Review [license](LICENSE), [copyright](COPYRIGHT.md), [third-party notices](THIRD-PARTY-NOTICES.md), [changelog](CHANGELOG.md), [contributing](CONTRIBUTING.md), [security](SECURITY.md), and [release gates](docs/RELEASE-CHECKLIST.md). The RC3 Windows regression and setup/launch tests passed on two different graphs, including a Unicode world filename and a live mismatch fallback. The final startup-only changes passed the authoring regression suite and the maintainer-reported Windows build, automatic Setup, circuit activation, clean shutdown and no-build Launch smoke test. The supplied backend log confirms V4.1 and matching graph hashes. These are functional checks, not a new performance benchmark; a smoke test from the actual integrated checkout remains a release gate. Review the upstream integration diff, exact supported versions and remaining rights before publishing.
