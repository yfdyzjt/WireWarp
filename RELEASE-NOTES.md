# WireWarp V4.3.0 — Targeted JunctionGate support

Adds automatic acceleration for supported 1×2 JunctionGate modules (wired lantern tile 42 above wired junction tile 424) to the V4.2 foundation. One normal Setup workflow, one executable, one named pipe and one frame runtime. Setup automatically selects the active local world whether or not JunctionGate modules are present; manual selection remains a fallback. Existing ordinary junctions retain their fixed-routing behavior. Existing V4.1/V4.0 acceleration, compact IPC, fast frontend and optional legacy campfires are preserved.

## Validation

Native scheduler and ordinary regression tests passed, plus mixed and module-only real C#–Zig transport and state parity on stub tiles. The live mixed test connected with matching graph hashes, and the tester confirmed all six dynamic circuits and ordinary pixel drivers behaved correctly. Original RGB tests measured 53.076/30.880 draw Hz at nominal 60/120 workloads, versus 53.016/30.701 historical baseline, with 261,414,784 applied outputs and zero missing. No material regression detected; separate sessions, not a universal speedup claim.

## Compatibility

Supported independent module topologies only; arbitrary feedback, direct logic-gate-to-dynamic interactions, unsupported devices, remote transmutation, very large mixed graphs and multiplayer are not established. Unsupported module worlds fall back to native wiring. Use local backups; reload after topology edits or guard faults. See docs/JUNCTIONGATES.md and docs/VALIDATION.md.

Source-only, GPL-3.0-only subject to rights review; original author yfdyzjt and contributor RussDev7. The tester confirmed automatic selection, correct backend modes, matching graph hashes and clean shutdown in both worlds using the final QoL package. The public validation wrappers are consolidated without changing execution code. Complete the integrated checkout smoke and maintainer review before publishing. No private evidence included.
