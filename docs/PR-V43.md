# Pull request — V4.3.0: Targeted JunctionGate support

**Base:** approved V4.2 revision. **Suggested branch:** release/v4.3. **Suggested tag after merge:** v4.3.0.

## Summary

- Detect exact wired lantern-over-junction modules, not all ordinary junctions.
- Attach graph-bound routing tapes and mutable orientation state to the normal backend Session. Keep existing Setup, profile selection, AOT and async frame transport.
- Preserve ordered outputs, guarded physical device application, four-color processing and safe native fallback for unsupported module worlds.
- Keep V4.2-compatible ordinary startup, no alternate runner or marker. Automatically select the active local world for both ordinary and module worlds; retain manual fallback.

## Testing

Targeted RC1 + Fix 1 native and C# regression acceptance completed across full and continuation logs. Mixed and module-only real-pipe integration passed (100/84 applied outputs, zero missing, matching digests). Live mixed startup matched compiled and loaded hashes; tester confirmed all six module circuits and ordinary pixel drivers behaved correctly, clean close. Ordinary RGB draw rates 53.076/30.880 Hz; zero missing across 261,414,784 outputs. Final QoL startup smoke passed for both ordinary and module worlds (automatic selection, matching graph hashes, correct backend modes and clean close). Obsolete validation wrappers were consolidated into Validate.cmd; ValidateV43.cmd and underlying tests remain. Historical synthetic performance is separate from targeted live data. See VALIDATION.md and BENCHMARKS.md.

## Review

Restricted independent components only; no universal vanilla or multiplayer equivalence claim. Preserve source history and original attribution, verify GPL-3.0-only permission scope, complete final checkout build/install smoke, and review diff before merge. Exclude all private evidence. No remote actions performed.
