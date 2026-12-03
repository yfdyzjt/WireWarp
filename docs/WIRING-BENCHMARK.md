# In-game wiring benchmark observations (December 1–3, 2026 UTC)

Single switch at (141, 2272); display rectangle (77, 2279), 116 × 65 tiles (7,540); world dimensions 8400 × 2400. Native runs measure synchronous `Wiring.HitSwitch` wall time. Accelerated runs measure elapsed time from input invocation to the first matching output sample, followed by two additional matching update checks. This is observed display completion, not full backend drain. Keep these timings separate from the controlled mixed-input backend benchmark.

## In-game wiring benchmark

Best observed single-activation timing per engine (December 1–3, 2026); the same minimum-of-successful-runs rule is applied to each version. All successful samples for the published engines, including the slower 0.4.2 sample, are retained in the technical methodology.

| Engine | Best observed time | Runs | Vanilla / best time |
|---|---:|---:|---:|
| Vanilla | 116,937.393 ms | 1 | 1× |
| WireWarp 0.1.0 | 174.302 ms | 1 | 670.89× |
| WireWarp 0.4.2 | 66.498 ms | 2 | 1,758.52× |

All three accelerated runs matched the expected 7,540-tile output state. These are best observed timings on one large circuit, not typical performance or a controlled release ranking. They predate the consolidated startup workflow. The best 0.4.2 sample is 2.621× faster than the original WireWarp sample. Vanilla denotes Terraria 1.4.4.9; 0.4.2 was measured on 1.4.5.8 using pre-renumbering builds. Native call duration and first matching output are different timing methods; saved-world hashes differ and the probe cannot independently verify WireWarp's campfire mode. Full samples, limitations and supplementary native timings follow below.

The optional standalone VanillaWiringBenchmark source (both Terraria versions) is included under `tools/VanillaWiringBenchmark/`. It is not part of the WireWarp mod or required at runtime.

## Individual successful accelerated runs

| Engine | Run | Input call (ms) | First match (ms) | Confirmed (ms) | Matching samples |
|---|---:|---:|---:|---:|---:|
| 0.1.0 | 1 | 3.4560 | 174.3015 | 191.2345 | 3 |
| 0.4.2 | 1 | 7.7869 | 229.8312 | 241.4148 | 3 |
| 0.4.2 | 2 | 5.0602 | 66.4976 | 80.0672 | 3 |

The two 0.4.2 samples have mean and median 148.1644 ms, and range 66.4976–229.8312 ms. The public graphic highlights the minimum observed time for each published engine, not expected performance. The cause of variability is not established. All three accelerated runs share identical initial, expected and final display digests. Incomplete sessions are excluded. Recorded mod version 4.2.0 maps to 0.4.2; the consolidated startup code was not measured. The benchmark mod's own campfire mode was native; WireWarp's internal mode is not independently verified by the probe.

## Supplementary native 1.4.5.8 results (not plotted)

Native legacy campfire compatibility samples: 110,009.9359 / 111,965.1137 / 110,259.2059 ms; mean 110,744.7518 ms. Each applied 69,120 legacy campfire calls with zero bounds rejections. The public chart uses only the historical native 1.4.4.9 baseline, with the simple label “Vanilla”. The modern native samples are retained for reproducibility, not pooled with the older baseline.

## Limitations

Matching display digests do not establish identical internal circuit state. Saved-world hashes differ; polling, hashing, frontend and OS scheduling can influence measurements. Repeat with identical world copies, game versions, verified mechanics and controlled background workload for a stronger comparison. The original 0.1.0 result and native 1.4.4.9 baseline are single samples. These are neither universal speedups nor controlled end-to-end acceleration ratios. The internal generic backend is **not** the standalone 0.1.0 release. The historical 6.584× mixed-input backend ratio remains valid within that benchmark only. The 16 × 16 mini-display benchmark is separate.

See the [optional benchmark tool](../tools/VanillaWiringBenchmark/README.md) for reproduction. Source: anonymized values from user-supplied benchmark archives. No private save hashes or paths are published.
