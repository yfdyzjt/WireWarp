# Final V0.4.2 consolidation — authoring checks

Base: the previous V0.4.2 public release source. Only startup/shutdown metadata and launcher selection were adapted from later experimental work. No dynamic routing or graph composition code was imported.

- Source comparison: all 24 Zig files, all IO C# files, graph/export/IPC shared source (except lifecycle notifications in Runtime.cs), and both optional benchmark tool trees are byte-identical to the base. Input, tick, output and synchronization logic unchanged. Custom 80×80 and 30×30 icons preserved.
- Python regression: 66 tests executed, 65 passed, one Windows-only skip. Includes ten new tests for active-world ticket validation, stale process identities, ambiguity, explicit prefix conflicts, changed load generations, missing exports, build failure, no-build reuse and launch return codes. Both benchmark journal suites passed ten tests each.
- Existing backend benchmark chart and data unchanged. Public in-game graph includes the historical vanilla baseline, original engine and V0.4.2 only. Both successful V0.4.2 measurements retained. All numbers remain historical, not measurements of this final startup port.
- The launcher uses a process-bound temporary JSON ticket published during local world startup and removed during shutdown. It does not inspect tiles. A manual selection fallback remains when no valid ticket exists. Launch requires Python but does not compile. The original backend's hash guard remains authoritative.
- No Windows, Zig, .NET or tModLoader runtime is available in the authoring environment. Native compilation and live operation were subsequently confirmed by the maintainer on Windows; see [reported local acceptance](VALIDATION.md#consolidated-v042-local-acceptance-reported-2026-12-03). Mocked tests are not a substitute for live acceptance.

## Final local smoke test

1. Close Terraria and any backend. Replace the mod source with the clean package, then Build + Reload. Keep a backup of the old install and world.
2. Ensure two or more saved export pairs exist. Open one local world and leave it waiting for the backend. Run `macha/Setup.cmd`. It should report `Active world:` with the correct prefix, build V4.1 and connect without a selection prompt.
3. Run `/ww status`. Confirm backend=v4.1, frontend=fast, matching compiled and loaded hashes in the backend log, and native campfires by default. On the historical transmutation fixture only, use `/ww campfire legacy` before activation. Activate a known circuit and verify output.
4. Exit the world normally. Confirm the backend exits cleanly. Reopen the same unchanged graph, run `macha/Launch.cmd`, verify it reuses the executable without building, and check `/ww status` again.
5. Open a different local backup world and run Setup to verify it selects the correct export rather than stale files. If a ticket is unavailable, use the manual fallback. Do not bypass the graph hash guard.

For full developer regression, close Terraria and run `macha/Validate.cmd` before Setup; it clears specialization. Preserve the clean source archive for GitHub, rather than committing generated graph-specific source.

## Documentation-only release refresh

All eight local smoke checks were subsequently reported complete. The production engine, scripts and benchmark CSVs are unchanged. Mixed-input SVG labels and its generator were updated; original measurements retained. JunctionProbe is an isolated optional tool and is not a runtime dependency. The native campfire crash on the historical fixture is documented in [compatibility notes](CAMPFIRE-COMPATIBILITY.md).

Refresh verification: 66 Python tests executed (65 passed, one Windows-only skip), and both benchmark journal suites passed (10 + 10). SVG generation and rendering checked. All pre-existing C#, Zig, CMD, icon and CSV files are byte-identical to the accepted base. The new probe source and icons match the archived DJ2 region tool exactly. No new Windows execution or probe build was performed in this refresh.
