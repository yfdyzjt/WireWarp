# V0.4.2 release gates

## Technical acceptance (RC3 baseline)
- [x] V4.1 recommended, V4.0/V3.5/generic and all frontend modes retained.
- [x] RC1/RC2 native regression and measured large-circuit backend/gameplay evidence; RC2 interactive builder and clean accelerated exit code 0.
- [x] RC3 Windows regression: 56 Python passes, 39 Zig passes / 5 skips, C# harnesses, 18 IPC responses, seven native pipe cases, startup/reopen fast defaults.
- [x] Setup and Launch on historical large benchmark world, graph match, automatic calibration, reuse and clean exit.
- [x] Second graph with Unicode filename: successful discovery, calibration, specialization, live AOT, warning and generic fallback on changed digest, clean disconnect.
- [x] Source-only V0.4.2 promotion; preserve tested simulation, device, transport and setup code; refresh metadata and release notes.
- [x] Seven SVG charts and anonymized benchmark data (validated RC2 baseline; earlier results retained in benchmark history).
- [x] GPL-3.0-only license text and upstream attribution included; original developer approval reported by maintainer.

## Consolidated startup acceptance (2026-12-03)
- [x] Maintainer reports all eight local smoke-test steps passed, including automatic Setup with multiple exports, V4.1/fast, working circuit, clean shutdown and no-build Launch reuse.
- [x] Supplied console confirms compiled/loaded graph digest match and V4.1; status screenshot confirms fast frontend.
- [x] Native-mode stack overflow on historical transmutation fixture documented with opt-in legacy workaround. General native-mode compatibility remains open.

## Maintainer checks before public push / stable tag
- [ ] Review the exact permission record and original revision; confirm rights to original frontend, backend, icons, any additional contributions, adapted game logic and dependencies. See THIRD-PARTY-NOTICES.md. GPL does not grant rights to third-party material. Preserve applicable notices.
- [ ] Reconcile this consolidated root layout with the actual upstream checkout, retaining original history and reference/shared implementations where appropriate. Inspect all additions/deletions and any existing build configurations. See GITHUB-INTEGRATION.md.
- [ ] Repeat a short Build + Reload and Setup/Launch smoke test from the actual integrated tree (version 0.4.2); use a backup and verify the appropriate campfire mode before activation, `/ww status`, matching graph digests and correct output. The pre-integration local acceptance passed; this remaining check is for the merged checkout, not a request to rerun all benchmarks.
- [ ] State the tested tModLoader/Terraria versions and platform accurately; do not claim untested multiplayer, all devices or universal vanilla equivalence. Expand compatibility tests as appropriate.
- [ ] Review IPC local trust boundary and enable private vulnerability reporting.
- [ ] Verify clean generic generated-source placeholder, no private graph data, cached profiles, binaries, logs or proprietary reference code in Git diff. For binaries provide corresponding source, build scripts and applicable notices.
- [ ] Obtain maintainer approval, merge release branch and tag the actual merged commit `v0.4.2`. Do not publish the private engineering handoff.

V0.4.2 is the final release source package prepared for maintainer review. This archive does not itself publish anything or certify all redistribution rights.
