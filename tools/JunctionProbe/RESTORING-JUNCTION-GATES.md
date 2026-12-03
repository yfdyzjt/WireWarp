# Restoring Junction Gate acceleration

This feature was intentionally left out of consolidated 0.4.2 because the planned circuit no longer required it. Benchmark variation did not establish a significant conventional-wiring regression. The final targeted experimental implementation was tested, but arbitrary dynamic topologies were not established. Keep ordinary execution unchanged.

## Exact recovery source

Use the separately retained historical source snapshot `WireWarp-V4.3.0-Targeted-Final-QoL-Source.zip` (SHA-256 `d467d403b758e83602618a8cb9750b8916d6e4d9fc107b9aad237a68f2444a9b`). It is included in the maintainer-only `WireWarp-JunctionGate-Engineering-Recovery.zip`, which is not part of the public release. Extract the snapshot into a separate worktree; do not overwrite the current release wholesale. Read its `START-HERE.md`, `docs/JUNCTIONGATES.md`, `docs/VALIDATION.md`, and `docs/PR-V43.md`. The exact source and scripts are authoritative; these notes are a map, not a substitute. The old development version is not a public release recommendation.

## Recovery steps

1. Branch from the current clean 0.4.2, preserve native default/opt-in legacy behavior, and record source hashes and existing test baselines.
2. Diff the historical snapshot against this base. Port the targeted module discovery, graph partition/physical guard, sidecar composition and session changes together; see the [implementation map](IMPLEMENTATION-NOTES.md). Keep current startup tickets, scripts and ordinary graph path. Reconcile protocol tags, response encoding, state lifetime, graph-hash checks and any API changes as a unit. Do not copy generated specialization or stale profiles.
3. Capture fresh native reference cases using this probe with WireWarp disabled. Validate each supported geometry and initial orientation, control-only and signal-only inputs, chaining, separate/simultaneous inputs, multi-color order, fanout and unreachable exits. Validate rejected topology and native fallback; reject unsupported candidates explicitly rather than freezing their routing.
4. Run the historical targeted validation harness (`macha/ValidateV43.cmd`). Supply a local small supported saved-world fixture. Check actual C#–Zig pipe integration, state digests, ordered outputs, graph hash guards, compiled/loaded mode, and disconnect/reset. Run ordinary `Validate.cmd` too. Test current Terraria version compatibility.
5. Live-test an isolated module world, a supported mixed static/dynamic world, and a large ordinary graph without module pairs. Verify ordinary V4.1 still runs; check 60/120 workload parity and repeated performance only after execution changes. Keep one normal runner and transport. On failure, retain the clean 0.4.2 release as the fallback; do not publish experimental code by default.

The previous broad discovery / RC3 experimental variants are historical, not the recommended base. Preserve private engineering evidence separately; no handoff, raw captures, or proprietary game files belong in the public repository.
