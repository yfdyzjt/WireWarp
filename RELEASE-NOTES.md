# WireWarp V0.4.2

Graph-specialized ahead-of-time wiring acceleration for Terraria via a tModLoader frontend and Zig backend. Built on the original WireWarp project by yfdyzjt.

## Highlights
- V4.1 AOT engine with compiled wire execution, packed gate metadata and ordered wave-local continuations; V4.0, V3.5 and generic alternatives retained.
- Fast frontend by default: optimized dispatch, reusable transport buffers, asynchronous IPC, compact16 lossless encoding where eligible, and specialized device execution.
- First-time setup via `macha/Setup.cmd`; subsequent launches via `macha/Launch.cmd`. Automatic world selection and graph-bound calibration; no benchmarks needed for normal use.
- SHA-256 mismatch warning and generic fallback, explicit backend selection, clean disconnection, optional historical campfire compatibility, native campfires by default.
- GPL-3.0-only, original attribution, regression tools, seven SVG diagrams and benchmark data.

## Measured performance
The validated large-circuit benchmark measured 6.584× backend acceleration and 84.81% less backend execution time (1,000 mixed events, seven rounds, ratio of medians). The V0.4.2 accelerated baseline measured 53.02 and 30.70 draw-callback Hz for nominal 60 and 120 Hz workloads, respectively, compared with 37.43 and 20.15 in separate historical generic runs. These are workload-specific historical measurements, not universal speedups, GPU FPS, or newly measured V0.4.2 results. See docs/BENCHMARKS.md.

## In-game wiring benchmark

Best observed single-activation timing per engine (December 1–3, 2026); the same minimum-of-successful-runs rule is applied to each version. All successful samples for the published engines, including the slower 0.4.2 sample, are retained in the technical methodology.

| Engine | Best observed time | Runs | Vanilla / best time |
|---|---:|---:|---:|
| Vanilla | 116,937.393 ms | 1 | 1× |
| WireWarp 0.1.0 | 174.302 ms | 1 | 670.89× |
| WireWarp 0.4.2 | 66.498 ms | 2 | 1,758.52× |

All three accelerated runs matched the expected 7,540-tile output state. These are best observed timings on one large circuit, not typical performance or a controlled release ranking. They predate the consolidated startup workflow. The best 0.4.2 sample is 2.621× faster than the original WireWarp sample. Vanilla denotes Terraria 1.4.4.9; 0.4.2 was measured on 1.4.5.8 using pre-renumbering builds. Native call duration and first matching output are different timing methods; saved-world hashes differ and the probe cannot independently verify WireWarp's campfire mode. See `docs/WIRING-BENCHMARK.md` for the full samples, limitations and supplementary native timings.

The optional standalone VanillaWiringBenchmark source (both Terraria versions) is included under `tools/VanillaWiringBenchmark/`. It is not part of the WireWarp mod or required at runtime.

## Compatibility and developer diagnostics

Native campfires remain default. For legacy campfire-based transmutation designs, run `/ww campfire legacy` before any wiring activation each time the world is opened and verify `/ww status`. A native-mode activation of a historical mixed-tile design caused a furniture-framing stack overflow; see `docs/CAMPFIRE-COMPATIBILITY.md`. Use local backups. The maintainer confirmed all eight consolidated startup smoke checks, including Build + Reload, automatic world selection and no-build Launch. This is not a new timing benchmark. Optional `tools/JunctionProbe/` preserves vanilla diagnostic tooling and recovery notes, not an active Junction Gate implementation. The mixed-input chart labels development milestones in semver style; Baseline denotes internal generic WireWarp, not Vanilla.
