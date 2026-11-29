//! SPDX-License-Identifier: GPL-3.0-only
const std = @import("std");
const Graph = @import("core/Graph.zig");
const Sim = @import("core/Sim.zig");
const D = @import("core/DynamicProgram.zig");
const T = std.testing;
const Batch = @import("core/DynamicBatch.zig");

test "DJ3c1 shifts and routing in actual Sim waves; ordered outputs, feedback, reset" {
    var arena = std.heap.ArenaAllocator.init(T.allocator);
    defer arena.deinit();
    const a = arena.allocator();
    var lamps = [_]Graph.Lamp{ .{ .gate = 0, .on = false, .initial = false }, .{ .gate = 1, .on = false, .initial = false } };
    var refs0 = [_]*Graph.Lamp{&lamps[0]};
    var refs1 = [_]*Graph.Lamp{&lamps[1]};
    var gates = [_]Graph.Gate{
        .{ .class = .gate_1, .lamps = &refs0, .wires = &.{2}, .state = false },
        .{ .class = .gate_1, .lamps = &refs1, .wires = &.{3}, .state = false },
    };
    var wires = [_]Graph.Wire{
        .{ .targets = &.{.{ .output_port = 5 }} },
        .{ .targets = &.{} },
        .{ .targets = &.{} },
        .{ .targets = &.{.{ .output_port = 40 }, .{ .lamp = 0 }, .{ .output_port = 40 }} },
    };
    var ports = [_]Graph.InputPort{ .{ .wires = &.{0,1} }, .{ .wires = &.{0} } };
    const g: Graph = .{ .wires = &wires, .lamps = &lamps, .gates = &gates, .input_ports = &ports };
    // Root shifts 18->36 then selects west. Gate 0 shifts back, selects east,
    // toggles gate 1. Gate 1 toggles gate 0 back, which may not emit twice.
    const tapes = [_]D.Tape{
        &.{},
        &.{ .{ .shift = .{ .junction = 0, .output = 90 } }, .{ .route = .{ .junction = 0, .side = 2, .exits = .{6,6,6,2} } }, .{ .target = .{ .output_port = 20 } }, .{ .target = .{ .lamp = 0 } }, .{ .jump = 6 }, .end, .end },
        &.{ .{ .shift = .{ .junction = 0, .output = 91 } }, .{ .route = .{ .junction = 0, .side = 2, .exits = .{5,2,5,5} } }, .{ .target = .{ .output_port = 30 } }, .{ .target = .{ .lamp = 1 } }, .{ .jump = 5 }, .end },
        &.{},
    };
    var state = try D.State.init(a, &g, &tapes, &.{1});
    defer state.deinit();
    var sim = try Sim.init(a, &g, 7);
    var batch = Batch.init(a, &sim, &state);
    defer batch.deinit();
    const expected = [_]i32{5,90,20,91,30,40,40};
    for (0..10000) |i| {
        const out = try batch.run(&.{0,1,0});
        try T.expectEqualSlices(i32, &(expected ++ [_]i32{5} ++ expected), out);
        try T.expectEqual(@as(u8,1), state.frames[0]);
        try T.expect(!lamps[0].on and !lamps[1].on);
        try T.expect(!sim.gate_state[0] and !sim.gate_state[1]);
        try T.expectEqual(@as(u64,@intCast((i+1)*6)), sim.checks);
    }
    try T.expectEqual(@as(u64,40000), state.shifts);
    try T.expectEqual(@as(u64,40000), state.routes);
    try T.expectEqual(@as(u64,40000), state.trips);
    const events = sim.events;
    try T.expectError(error.BadBatch, batch.run(&.{0,99}));
    try T.expectEqual(events, sim.events);
    sim.aot_enabled = true;
    try T.expectError(error.BadDynamicSession, sim.eventDynamic(0, &state));
    sim.aot_enabled = false;
    batch.reset();
    try T.expectEqual(@as(u64,0), state.routes);
    try T.expectEqualSlices(i32, &expected, try batch.run(&.{0}));
}

test "DJ3c1 reject unsafe sidecars before execution" {
    var wires = [_]Graph.Wire{.{ .targets = &.{} }};
    const g: Graph = .{ .wires = &wires, .lamps = &.{}, .gates = &.{}, .input_ports = &.{} };
    const a = T.allocator;
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{}, &.{1}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.end}}, &.{0}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.{ .jump = 0 }, .end}}, &.{1}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.{ .jump = 2 }, .end}}, &.{1}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.{ .shift = .{ .junction = 1, .output = 5 } }, .end}}, &.{1}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.{ .target = .{ .lamp = 0 } }, .end}}, &.{1}));
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.{ .target = .{ .output_port = -1 } }}}, &.{1}));
    wires[0].targets = &.{.{ .output_port = 1 }};
    try T.expectError(error.BadProgram, D.State.init(a, &g, &.{&.{.end}}, &.{1}));
}

// Same gate targets in a normal wire and in a dynamic tape: exercise the actual
// probabilistic fault gate and compare RNG stream, lamps, dirty checks and outputs.
test "DJ3c1 same scheduler RNG parity with static targets" {
    var arena = std.heap.ArenaAllocator.init(T.allocator);
    defer arena.deinit();
    const a = arena.allocator();
    var l0 = [_]Graph.Lamp{ .{ .gate=0, .initial=true, .on=true }, .{ .gate=0, .initial=false, .on=false } };
    var l1 = l0;
    var r0 = [_]*Graph.Lamp{ &l0[0], &l0[1] };
    var r1 = [_]*Graph.Lamp{ &l1[0], &l1[1] };
    var gates0 = [_]Graph.Gate{.{ .class=.fault_n, .lamps=&r0, .wires=&.{1}, .state=false }};
    var gates1 = [_]Graph.Gate{.{ .class=.fault_n, .lamps=&r1, .wires=&.{1}, .state=false }};
    const targets = [_]Graph.Target{ .{ .lamp_on_fault=0 }, .{ .fault_gate=0 }, .{ .fault_gate=0 }, .{ .output_port=3 } };
    var w0 = [_]Graph.Wire{ .{ .targets=&targets }, .{ .targets=&.{.{ .output_port=7 }} } };
    var w1 = w0;
    w1[0].targets = &.{};
    var ports = [_]Graph.InputPort{.{ .wires=&.{0} }};
    const g0: Graph = .{ .wires=&w0, .lamps=&l0, .gates=&gates0, .input_ports=&ports };
    const g1: Graph = .{ .wires=&w1, .lamps=&l1, .gates=&gates1, .input_ports=&ports };
    const tape = [_]D.Op{ .{.target=targets[0]}, .{.target=targets[1]}, .{.target=targets[2]}, .{.target=targets[3]}, .end };
    const tapes = [_]D.Tape{ &tape, &.{} };
    var d = try D.State.init(a,&g1,&tapes,&.{1}); defer d.deinit();
    var s0 = try Sim.init(a,&g0,123);
    var s1 = try Sim.init(a,&g1,123);
    for (0..10000) |_| {
        try T.expectEqualSlices(i32,try s0.event(0),try s1.eventDynamic(0,&d));
        try T.expectEqual(s0.checks,s1.checks);
        try T.expectEqualSlices(bool,s0.gate_state,s1.gate_state);
        try T.expectEqualSlices(u32,s0.fault_hits,s1.fault_hits);
        for (l0,l1) |x,y| try T.expectEqual(x.on,y.on);
    }
    try T.expectEqual(s0.rng.int(u64),s1.rng.int(u64));
}

test "DJ3c1 persistent state, two junctions, empty exit, old/new ordered route" {
    var arena = std.heap.ArenaAllocator.init(T.allocator);
    defer arena.deinit();
    const a = arena.allocator();
    var wires = [_]Graph.Wire{.{.targets=&.{}}, .{.targets=&.{}}, .{.targets=&.{}}};
    var ports = [_]Graph.InputPort{
        .{.wires=&.{0}}, .{.wires=&.{1}}, .{.wires=&.{2}},
        .{.wires=&.{0,2}}, .{.wires=&.{2,0}},
    };
    const g: Graph = .{ .wires=&wires,.lamps=&.{},.gates=&.{},.input_ports=&ports };
    const tapes = [_]D.Tape{
        &.{.{.shift=.{.junction=0,.output=90}},.end},
        &.{.{.shift=.{.junction=1,.output=91}},.end},
        &.{
            .{.route=.{.junction=0,.side=2,.exits=.{6,1,6,4}}},
            .{.route=.{.junction=1,.side=3,.exits=.{6,6,2,6}}},
            .{.target=.{.output_port=20}},.end,
            .{.target=.{.output_port=10}},.end,.end,
        },
    };
    var d = try D.State.init(a,&g,&tapes,&.{1,1}); defer d.deinit();
    var sim = try Sim.init(a,&g,1);
    var batch = Batch.init(a,&sim,&d); defer batch.deinit();
    try T.expectEqualSlices(i32,&.{},try batch.run(&.{2})); // 18/18
    try T.expectEqualSlices(i32,&.{91,20,20},try batch.run(&.{1,2,2})); // 18/36
    try T.expectEqualSlices(i32,&.{90,10},try batch.run(&.{3})); // shift before route 36/36
    try T.expectEqualSlices(i32,&.{10,90},try batch.run(&.{4})); // route before shift 18/36
    try T.expectEqualSlices(i32,&.{90,91,10},try batch.run(&.{0,1,2})); // 36/18
    try T.expectEqualSlices(u8,&.{2,1},d.frames);
    batch.reset();
    try T.expectEqualSlices(i32,&.{},try batch.run(&.{2}));
    try T.expectEqualSlices(u8,&.{1,1},d.frames);
    // Independent boolean reference; no tape interpretation in the oracle.
    var rng = std.Random.DefaultPrng.init(4203);
    const random = rng.random();
    var left = false;
    var lower = false;
    for (0..10000) |_| {
        var input: [32]i32 = undefined;
        var expected: [64]i32 = undefined;
        var n: usize = 0;
        for (&input) |*port| {
            port.* = @intCast(random.uintLessThan(u32,5));
            if (port.* == 4) {
                if (left or lower) { expected[n] = if (left) 10 else 20; n += 1; }
            }
            if (port.* == 0 or port.* == 3 or port.* == 4) {
                left = !left; expected[n] = 90; n += 1;
            }
            if (port.* == 1) { lower = !lower; expected[n] = 91; n += 1; }
            if (port.* == 2 or port.* == 3) {
                if (left or lower) { expected[n] = if (left) 10 else 20; n += 1; }
            }
        }
        try T.expectEqualSlices(i32,expected[0..n],try batch.run(&input));
        try T.expectEqual(@as(u8,if (left) 2 else 1),d.frames[0]);
        try T.expectEqual(@as(u8,if (lower) 2 else 1),d.frames[1]);
    }
}
