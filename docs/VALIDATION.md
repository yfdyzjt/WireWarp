# Validation — V0.4.2

V4.1 native and live validation is historical evidence. V4.1 had 39 native Zig passes, five skipped Unix-specific tests on Windows, 44 Python unit tests and exact reference-simulator parity across the synthetic and large-circuit traces. Both V4.0 and V4.1 live connections reported matching compiled/loaded graph digests and intended modes. The eight comparison runs applied 804,688,744 activations with zero missing mappings; count equality does not prove vanilla equivalence.

## Historical RC1 authoring checks
48 Python unit tests passed (14 generator + 10 fusion + 6 regions + 7 stage summary + 4 packed gates + 3 continuations + 4 release setup). 5,000 randomized compact protocol streams, 10,000 malformed lengths and seven buffer cases passed. Source audit: simulation core and all IO device files unchanged. Native Zig, Windows CMD, .NET and tModLoader not available in the authoring environment; native RC1 tests were not executed. Subsequent user-provided Windows logs confirmed RC1 native builds, all C# harnesses (host stubs), seven actual named-pipe cases, large-circuit parity, and accelerated gameplay. The generic session exited with a clean frontend-closed message. Both RC1 accelerated gameplay exports had matching mode, zero missing mappings, 255,008,884 applied activations total. RC2 later confirmed accelerated closure with exit code 0.

## RC2 scope
Simulation core and IO device source are unchanged. RC2 updates setup, packaging, version labels, diagnostics and documentation. The new builder test checks the sibling layout and invokes actual Windows CMD in a temporary tree to test six safe no-build cases. Windows-specific tests must run on Windows; Linux skips them.

## RC2 native acceptance (completed)
User Windows logs show 50/50 Python tests, 39 Zig passes (5 skipped), C# frontend/device tests, 18 transport responses, seven actual backend pipe cases, full large-circuit parity, interactive V4.1 build and live matching SHA-256 digests. Accelerated exit code 0 confirmed. See RC2 derived data in BENCHMARKS.md.

## RC3 startup scope
Fast frontend default and trace reset, plus convenience wrappers. Core, IPC and device handlers unchanged. New Python setup tests exercise discovery, explicit/custom paths, cancellation, ambiguous unattended setup, failure/no-launch and exit-code propagation with mocked processes. C# harness now checks startup/reopen defaults. Windows smoke tests subsequently passed as detailed below.

## Windows developer acceptance
From `macha` with Terraria closed:

```bat
call Validate.cmd
```

Requires .NET 8 SDK (not only runtime). Compiles generic backend and runs standalone frontend dispatch, device, named-pipe mock frontend and actual backend-pipe smoke projects. The actual backend test uses a unique pipe and `--empty`; it tests clean close, startup/shutdown message exchange, truncated header/body, bad magic, invalid request tag and request ID gap. It does not exercise world simulation. A clean pipe closure must return exit code 0; malformed data must return nonzero. Unexpected Win32 codes remain errors, not silently swallowed. `Validate.cmd` clears the generated specialization; preserve your prior binaries and rebuild AOT before live use. Report failures with full console output.

Historical fixed-port native suite (actual dev graph; explicit prefix):

```bat
set "WWORLD=%USERPROFILE%\Documents\My Games\Terraria\tModLoader-dev\Worlds\world"
call InitializeAOT.cmd /nopause && call BenchmarkV042.cmd /nopause && call BenchmarkRGB.cmd
```

Synthetic suite clears the generated source. The final fixed-port suite regenerates it. Preserve the locally calibrated mask profile to reproduce V4.1 comparisons. For an arbitrary graph use the generic tests and `zig build aot-bench --release=fast -- "<prefix>.wwld" 1000 7` after building a specialization; the benchmark needs valid inputs and `.wwir/.wwio` files, not a real `.wwld` file.

## Game acceptance
Build + Reload active mod source. Test generic/reference first on a backed-up test world, then V4.0 and V4.1 with same graph, settings and same frontend mode. Verify `/ww status` before each test. Use `/ww frontend fast`, `/ww campfire legacy` only for circuits that require the historical legacy campfire behavior, `/ww trace off`, `/ww capture off`; benchmark 30 seconds at 60 and 120 nominal workload labels. Repeat in reversed order. Exit world normally; log clean closure, backend exit code and any faults. Deliberately use a mismatched specialization on a separate test copy to confirm explicit generic fallback and warning; do not edit hashes. Keep a record of mode, loaded digest, frontend mode, actual draw/update/input rates, allocations and received/applied/missing.

Additional release tests: standalone deterministic and probabilistic gates, overlapping transmutation footprints, normal and legacy campfires, multi-input gates, output order and timing against vanilla (seed/control RNG where feasible; otherwise separate statistical testing), unsupported/malformed tiles, multiplayer/server notifications and framing, repeated activation and oversized IDs, reset/sync/reopen, deliberate malformed IPC, regression fanout. Do not treat a pass on reference-simulator parity as universal vanilla proof. Modern non-legacy workload performance has not been measured in this comparison. The inherited auto-start waits for the backend and the input hook intercepts HitSwitch; review behavior outside supported wiring before claiming plug-and-play use.

## Repeatable startup smoke test
On Windows, run Validate.cmd with Terraria closed, then Build + Reload the new frontend. Open a local backup world and leave it waiting; run Setup.cmd, confirm the active world is selected without a prompt and confirm V4.1 active. With no valid ticket, verify manual export selection separately. Do not issue frontend or trace commands; `/ww status` should already show frontend=fast, deviceFast=True, backend=v4.1 and campfire=native. For circuits requiring legacy campfire behavior, enable that mode before their first activation. Test normal operation, exit, then reopen the same world and use Launch.cmd. Confirm fast mode persists as the startup default, and clean backend exit code 0. Check multiple exported worlds, custom path, cancel, and failure paths with no stale launch. Test a different graph and verify generic fallback and warning. Repeat when the engine, tooling or environment changes.

## RC3 Windows acceptance (reported 2026-11-27)

- Full native regression script succeeded: 56 Python unit tests (including Windows builder and six quick-start tests), 39 Zig passes / 5 skips, startup and reopen defaults, 1,000 decoder checks, six frontend modes, 2,000 actual-handler sequences on stub storage (80,000 activations per path), 18 transport responses and seven real backend named-pipe cases. Host stubs are not Terraria itself.
- On the historical large benchmark world (17 inputs, 1,316 outputs), Setup discovered and built the correct export, automatically calibrated 283 of 3,335 candidate mask wires, matched loaded and compiled digests, and entered V4.1. Launch reused that specialization without a build. A clean exit returned 0. A failed connection before the world was opened was correctly reported.
- A second circuit with a Unicode filename (18,404 inputs, 37,193 outputs, 225,152 lamps, 92,657 gates, 92,727 wires) was discovered, calibrated (15 of 928 candidates), generated 1,024 fused ports and 5,052 plan entries, compiled, matched digests and entered V4.1. Its next session exported a different digest; Launch warned and used generic. Both sessions closed cleanly. The backend console displayed the Unicode filename with apparent encoding artifacts, but file access succeeded.
- User reports correct operation. The startup/reopen harness confirms fast defaults; the RC3 live status screenshot was not available for independent inspection. No new gameplay timing exports were supplied for RC3 or the second world.
- V0.4.2 promotion changes labels, version metadata, documentation and a validation alias only. The original promotion was not itself compiled in Windows; RC3 native results applied to its unchanged execution and then-existing setup code. The final consolidation adds startup metadata and changes setup scripts only; see the new checks below. Broader compatibility, multiplayer, and full vanilla parity remain unestablished.

## Final V0.4.2 consolidation checks (2026-12-03)
- 65 Python passes, one Windows-only skip (66 total), including ten active-world tests with mocked process identity and launch. All Zig files, device handlers, transport code, graph exporter and input/frame execution methods match the previous V0.4.2 source. Only lifecycle notifications were added to Runtime.cs, with registration/cleanup in the mod class.
- Test with two or more saved export pairs. Open one local world; Setup must select it automatically. Close/reopen and Launch must reuse without compilation. Test another world with Setup, check the compiled and loaded graph hashes, and confirm clean exit.
- A ticket is published only during a local single-player startup. It is atomically replaced, process-start-bound, and includes a unique load generation. The launcher refuses stale or ambiguous selections, verifies the export pair exists and rechecks the ticket after compilation. If ticket publication fails, ordinary manual setup remains available. The backend hash guard remains authoritative.
- Author-side Windows process API, C# compilation, actual CMD, Zig and live tModLoader were not executed. The maintainer subsequently completed the local acceptance below. Previous performance measurements are historical; no new performance claim is made for the startup changes.

See [final consolidation checks and smoke test](CONSOLIDATION-CHECKS.md).

## Consolidated V0.4.2 local acceptance (reported 2026-12-03)

The maintainer confirmed all eight smoke-test steps: replaced ModSources, Build + Reload, opened a local backup with multiple saved exports, automatic Setup selection, V4.1/fast status, known circuit output, clean backend shutdown, and reopen/no-build Launch. The supplied Setup console reports 17 inputs, 1,316 outputs, 451,463 lamps, 327,611 gates, 131,748 wires, 283 of 3,335 mask candidates, eight fused ports and 14 plan entries; loaded and compiled graph SHA-256 matched and `backend execution: v4.1` was reported. The status screenshot confirms `frontend=fast`, `backend=v4.1`, `ipc=compact16-supported`, dense mappings and `deviceFast=True`. The screenshot was taken before input activity (zero hits/sent/applied), so functional output and Launch reuse are maintainer confirmations rather than independent measured traces. Clean frontend closure appears in the console. No new benchmark was run.

A separate native-mode activation in the historical transmutation fixture caused a stack overflow. See [campfire compatibility](CAMPFIRE-COMPATIBILITY.md) for the confirmed failing path and required legacy-mode procedure. This is an open compatibility limitation, not a failed automatic setup test. The documentation-only repack leaves the tested production source and scripts unchanged. Integrated-checkout smoke, broader device/multiplayer compatibility and rights review remain separate release gates.
