# V4.3.0 release checklist

- [x] Fresh V4.2 base, single normal runner and startup workflow.
- [x] Native and ordinary regression tests on Targeted RC1; Fix 1 continuation completed mixed and module-only tests.
- [x] Live mixed Setup, matching graph hashes, all six modules and ordinary RGB pixel drivers user-confirmed, clean close.
- [x] Original RGB startup and 60/120 gameplay regression; actual V4.1 mode, zero missing, no detected material slowdown. Separate compiled/loaded console hashes and shutdown not supplied for those runs.
- [x] Document supported configurations, limitations, native fallback, guard failure, and evidence scope.
- [x] Final version labels, source-only package, reproducible SVGs and anonymized benchmark CSVs; generic AOT placeholder.
- [x] Final QoL package: automatic selection, matching graph hashes, correct backend modes and clean shutdown confirmed in both local worlds.
- [x] Consolidate validation wrappers, retain regression tests and regenerate distribution checksums.
- [ ] Review upstream diff, license scope, notices and permissions; preserve history and existing tags.
- [ ] Short smoke from final integrated GitHub checkout (distinct from the completed package smoke): Build + Reload, normal Setup on local backup, confirm version and matching compiled/loaded hashes, representative pulses and clean exit. Verify automatic selection without a menu in both ordinary and module worlds, connected-state refusal to relaunch, correct mode/hash, and clean exit. No repeat of benchmark suite required unless execution code changes.
- [ ] Obtain maintainer approval, merge, tag v4.3.0 and publish release notes. No remote action performed.
