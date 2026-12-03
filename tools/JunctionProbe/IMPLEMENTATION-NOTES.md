# Historical implementation map

## Module definition and supported scope

The targeted feature detects a wired 1×2 vertical pair: hanging lantern (Tile ID 42) directly above junction box (Tile ID 424). Supported initial lantern FrameX is 0 or 18, FrameY=0; junction FrameX=lantern FrameX+18, FrameY=0. Signal and control colors are disjoint at the pair. A control pulse changes the junction orientation by transmutation; subsequent signals follow the current route. Ordinary junctions without the exact wired pair remain fixed-topology. The targeted load scan detected only candidate pairs, not every conventional junction as a dynamic module. Never infer support merely from tile IDs or nearby wiring.

## Where the historical code lives

Paths refer to the separately archived targeted source tree, not installed 0.4.2. Read the actual code and tests before porting.

| Area | Source / purpose |
|---|---|
| Frontend startup | `WireWarp/JunctionGateStartup.cs`, `WireWarp/LiveMixedWorld.cs`, `WireWarp/WireWarp.cs`: candidate scan, export and session lifecycle. |
| Discovery / region model | `WireWarp/Shared/Experimental/AutomaticDynamicDiscovery.cs`, `GeneralDynamicRegion.cs`, `DynamicRoute.cs`: topology, ports, routes and admissibility. |
| Partition / physical protection | `MixedWorldPartition.cs`, `MixedPhysicalGuard.cs` in the same experimental directory: static/dynamic split and protection of module, fixed junction and logical cells from ordinary output footprints. |
| Graph composition / build | `macha/tools/compose_mixed_graph.py`, `junction_setup.py`, `read_world_tiles.py`: graph-bound sidecar, setup and headless geometry; keep ordinary graph hash and profile selection authoritative. |
| Backend | `macha/src/bridge/JunctionSession.zig`, `MixedFrames.zig`; `macha/src/core/DynamicProgram.zig`, `DynamicBound.zig`, `DynamicIsolation.zig`, `DynamicBatch.zig`: guarded program, binding, isolation, ordered scheduling and mixed response. |
| Integration | Historical changes to shared Runtime, protocol, session and build files must travel together. Compare the full trees rather than copying a few methods; do not change the ordinary V4.1 path. |
| Validation | `macha/src/DynamicSchedulerTests.zig`, `macha/tools/test_junction_setup.py`, `test_mixed_composition.py`, `test_world_mixed.py`, `test_third_exit_model.py`, targeted validation and live-mixed harnesses; actual names are in the snapshot. |

## Execution and guard rules

One `macha.exe serve` runner and existing named pipe. Ordinary SyncTo for fixed graph, explicit SyncJunctions for a graph-bound dynamic program attached to the same session. Preserve ordinary AOT isolation, ordered frame and output application, four-color order, wave boundaries, RNG and compact/RLE encoding. The mixed program retains authoritative dynamic state within the session; discard on close, re-sync from a clean world. No per-junction IPC or recompilation per pulse. The optional digest command checks state. No dynamic route machinery on ordinary graphs in consolidated 0.4.2.

Historical restrictions include sealed independent components, restricted static devices, bounded guarded cells (65,536), bounded loader (64 MiB) and logical node cap (1 million). Reject reachable dynamic fanout, cycles/rejoins, same-color mutation, multiple switch roots within a color tree, direct gate-to-dynamic interactions, unsupported devices, multi-tile input aliases, IO extras, arbitrary remote transmutation of routing, and unsafe static output footprints. Ordinary control-tree fanout and unreachable third exits were handled in the targeted implementation. Unsupported module worlds explicitly fell back to native wiring. A failed in-flight frame is discarded, not replayed; partial physical writes are not rolled back. Reload a backup on guard/transport fault or topology change. Multiplayer was not established.

## Historical acceptance and limitations

The targeted validation record reports 11/11 scheduler tests in both ReleaseSafe and ReleaseFast, ordinary native regression 39 passes / 5 skips, named-pipe and frontend/device parity, and two mixed integration cases after fixing obsolete client references. Saved geometry had 12 modules and 17 dynamic input ports; mixed case also had 81 static inputs, 100 total outputs received/applied, zero missing and matching state/graph digests. Module-only case had 84 outputs and matching digest. These integration tests used stub tiles with actual native backend and C# transport, not independent vanilla gameplay replay. Live local tests confirmed all six module circuits and ordinary outputs in the unmarked fixture (98 inputs, 224 outputs, mixed-v4.1), matching compiled/loaded graph hashes and clean exit. No independent final targeted live digest screenshot was supplied. Earlier DJ3c2b and RC3 experiments are separate historical evidence. The large conventional fixture had zero exact pairs; normal V4.1 remained active. See the archived targeted `docs/VALIDATION.md` for exact chronology and further limits. Do not generalize these counts or parity to unsupported topologies or newer Terraria releases.

The original probe is retained for fresh vanilla snapshots, not proof of internal wave order. Any revived engine requires fresh comparative tests and a separate development branch.
