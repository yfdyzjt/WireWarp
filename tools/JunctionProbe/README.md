# JunctionProbe — optional developer tool

Recovered, unmodified JunctionProbe 0.1.1 source and original icons from the DJ2 region diagnostic stage. It is a standalone observation mod, not an accelerator, not a WireWarp dependency, and not loaded by Setup or Launch. The production 0.4.2 engine does not include dynamic Junction Gate execution.

## Installation and capture

1. Close Terraria. Copy the nested `JunctionProbe/` directory (containing `build.txt`) into the compatible development tModLoader `ModSources` directory. Build + Reload. Disable WireWarp and other wiring-changing mods before capturing native behavior.
2. Load a local single-player backup fixture. Identify the exact tile coordinates of the switch, lantern, junction, and all reachable outputs. Use `/wwj watch X Y` or `/wwj watchbox X1 Y1 X2 Y2` (inclusive corner coordinates). Replace placeholders with actual integers. `box` is an alias. Max 1,024 distinct watched tiles.
3. Use `/wwj sample` to capture baseline, then `/wwj trace changes` (baseline plus changed tiles) or `/wwj trace on` (full snapshots). Activate the switches individually and record order. Capture each initial orientation and control/signal ordering, including two chained modules and independent controls. Do not change watch coordinates during tracing.
4. Use `/wwj trace off`, `/wwj status`, `/wwj clear` as needed. Trace automatically stops at 128 outer HitSwitch calls. Find `WWJ` entries in tModLoader `client.log`. Keep raw world data and logs private. Reset/restore fixture between independent cases. Watch list resets on world load/unload.

The hook calls the original HitSwitch once and observes before/after tile states (type, presence, FrameX/Y, four wire flags, actuation). It does not capture internal HitWireSingle order or asynchronous backend completion. It cannot prove ordered internal parity by itself. Do not treat it as a timing benchmark. Source is preserved, not recompiled in this packaging pass.

Read [RESTORING-JUNCTION-GATES.md](RESTORING-JUNCTION-GATES.md) and [IMPLEMENTATION-NOTES.md](IMPLEMENTATION-NOTES.md) before reviving dynamic execution. See repository LICENSE and attribution; confirm redistribution scope as for the main project.