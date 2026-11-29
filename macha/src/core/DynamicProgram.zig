//! SPDX-License-Identifier: GPL-3.0-only
//! DJ3c1 headless wire-phase instruction sidecar. No Terraria exporter yet.
//! Each tape is an ordered, forward-only program replacing one empty wire.
const std = @import("std");
const Graph = @import("Graph.zig");

pub const Error = error{BadProgram} || std.mem.Allocator.Error;
pub const Op = union(enum) {
    target: Graph.Target,
    // Model a previously verified frame18 <-> frame36 lantern transition.
    // The physical lantern output must appear at this same position in the output stream.
    shift: struct { junction: usize, output: i32 },
    // Incoming side: N=0,E=1,S=2,W=3. Exits point to instructions, not tiles.
    route: struct { junction: usize, side: u2, exits: [4]usize },
    jump: usize,
    end,
};
pub const Tape = []const Op;

pub const State = struct {
    alloc: std.mem.Allocator,
    graph: *const Graph,
    tapes: []const Tape,
    initial: []const u8,
    frames: []u8,
    shifts: u64 = 0,
    routes: u64 = 0,
    trips: u64 = 0,

    // Borrow immutable tapes and initial states for the life of this state.
    // Caller must not mutate graph topology while active.
    pub fn init(a: std.mem.Allocator, g: *const Graph, tapes: []const Tape, initial: []const u8) Error!State {
        if (tapes.len != g.wires.len) return error.BadProgram;
        for (initial) |s| if (s != 1 and s != 2) return error.BadProgram;
        for (tapes, g.wires) |tape, wire| {
            if (tape.len == 0) continue;
            if (wire.targets.len != 0) return error.BadProgram;
            if (std.meta.activeTag(tape[tape.len - 1]) != .end) return error.BadProgram;
            for (tape, 0..) |op, pc| switch (op) {
                .target => |t| switch (t) {
                    .lamp, .lamp_on_fault => |li| {
                        if (li >= g.lamps.len) return error.BadProgram;
                        if (g.lamps[li].gate >= g.gates.len) return error.BadProgram;
                    },
                    .fault_gate => |gi| {
                        if (gi >= g.gates.len) return error.BadProgram;
                        const class = g.gates[gi].class;
                        if (class != .fault_1 and class != .fault_n) return error.BadProgram;
                    },
                    .output_port => |p| if (p < 0) return error.BadProgram,
                },
                .shift => |s| if (s.junction >= initial.len or s.output < 0) return error.BadProgram,
                .route => |r| {
                    if (r.junction >= initial.len) return error.BadProgram;
                    for (r.exits) |dest| if (dest <= pc or dest >= tape.len) return error.BadProgram;
                },
                .jump => |dest| if (dest <= pc or dest >= tape.len) return error.BadProgram,
                .end => {},
            };
        }
        return .{ .alloc = a, .graph = g, .tapes = tapes, .initial = initial, .frames = try a.dupe(u8, initial) };
    }
    pub fn deinit(self: *State) void { self.alloc.free(self.frames); }
    pub fn reset(self: *State) void {
        @memcpy(self.frames, self.initial);
        self.shifts = 0;
        self.routes = 0;
        self.trips = 0;
    }
    // No routing allocation; existing Sim.out may grow just as on static events.
    pub fn trip(self: *State, sim: anytype, wire: usize) std.mem.Allocator.Error!bool {
        const tape = self.tapes[wire];
        if (tape.len == 0) return false;
        self.trips += 1;
        var pc: usize = 0;
        while (true) {
            switch (tape[pc]) {
                .target => |t| try sim.tripTarget(t),
                .shift => |s| {
                    try sim.tripTarget(.{ .output_port = s.output });
                    self.frames[s.junction] = 3 - self.frames[s.junction];
                    self.shifts += 1;
                },
                .route => |r| {
                    const side: usize = r.side;
                    const exit = if (self.frames[r.junction] == 1) 3 - side else side ^ 1;
                    self.routes += 1;
                    pc = r.exits[exit];
                    continue;
                },
                .jump => |dest| { pc = dest; continue; },
                .end => return true,
            }
            pc += 1;
        }
    }
};
