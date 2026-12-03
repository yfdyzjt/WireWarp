# Optional VanillaWiringBenchmark 0.2.0

Standalone source tools used for the historical large-circuit tests. Select the folder for your Terraria/tModLoader branch. Copy **only** its `VanillaWiringBenchmark` child folder to the active tModLoader `ModSources`, then Build + Reload. Do not install both simultaneously. WireWarp itself does not depend on this tool. Disable the benchmark for ordinary play. Each version includes its original license, icons, README, summarizer, tests and checksum manifest.

- [Terraria 1.4.4.9 / stable](1.4.4.9/README.md): native legacy campfires.
- [Terraria 1.4.5+ / dev](1.4.5/README.md): optional native legacy campfire override; use WireWarp's own campfire command when accelerated.

Use disposable identical initial world copies, initialize all relevant sections, disable Auto Pause, stop automatic inputs, and close chat after scheduling. `/vb pulse` and `/vb capture` require native-only wiring; `/vb measure` supports WireWarp and uses a reference captured on native wiring. Match mechanics; the probe cannot verify WireWarp's internal mode. Capture limit 16,384 tiles. For the historical 116×65 display the input is (141,2272) and the output rectangle (77,2279,116,65); these are examples, not universal coordinates. No reference file or private world is bundled. The native summarizer does not summarize output-completion journals; inspect those separately. Repeat independent trials and preserve all successful samples. No benchmark runtime logic was modified for inclusion.
