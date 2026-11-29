//! SPDX-License-Identifier: GPL-3.0-only
//! In-process batch API for future transport. No IPC or physical writes here.
const std = @import("std");
const Sim = @import("Sim.zig");
const D = @import("DynamicProgram.zig");
const Batch = @This();
alloc: std.mem.Allocator,
sim: *Sim,
state: *D.State,
out: std.ArrayList(i32) = .empty,
poisoned: bool = false,
isolated_ports: ?[]bool = null,
mixed_aot: bool = false,
pub const Error = error{BadBatch, BadDynamicSession, Poisoned} || std.mem.Allocator.Error;
pub fn init(a: std.mem.Allocator, sim: *Sim, state: *D.State) Batch {
    return .{ .alloc=a, .sim=sim, .state=state };
}
pub fn deinit(self: *Batch) void {
    if (self.isolated_ports) |p| self.alloc.free(p);
    self.out.deinit(self.alloc);
}
// Only a fresh graph-bound session may request mixed mode, using the exact
// graph bytes from which its Sim was compiled. Do not use on arbitrary Sim.
pub const IsolationMode = enum { generic, auto, v40 };
pub fn prepareIsolation(self: *Batch, wwir: []const u8, mode: IsolationMode) !void {
    if (self.isolated_ports != null or self.sim.events != 0 or self.poisoned or self.sim.aot_enabled or self.sim.regions_enabled or self.sim.packed_enabled or self.sim.continuation_enabled) return error.BadDynamicSession;
    const ports = (try @import("DynamicIsolation.zig").classify(self.alloc,self.sim.g,self.state)) orelse return;
    self.isolated_ports=ports;
    var has_static=false; var has_dynamic=false;
    for (ports) |p| { if (p) { has_dynamic=true; } else { has_static=true; } }
    if (mode!=.generic and has_static and has_dynamic) {
        self.mixed_aot=if(mode==.v40) self.sim.enableAotV40(wwir) else self.sim.enableAot(wwir);
        if(!self.mixed_aot) {
            self.sim.aot_enabled=false;self.sim.regions_enabled=false;self.sim.packed_enabled=false;self.sim.continuation_enabled=false;
        }
    }
}
fn isolatedEvent(self: *Batch, port: i32) Error![]const i32 {
    const ports=self.isolated_ports orelse return self.sim.eventDynamic(port,self.state);
    if (!ports[@intCast(port)]) return self.sim.event(port);
    // Proven output-only event: disable acceleration before calling the
    // original guarded dynamic scheduler. No gates, dirty flags, RNG, region
    // masks or lazy lamp state can be mutated by this event. The ordinary
    // static event path remains byte-for-byte unchanged.
    const sim=self.sim;
    const flags=.{sim.aot_enabled,sim.regions_enabled,sim.packed_enabled,sim.continuation_enabled};
    sim.aot_enabled=false; sim.regions_enabled=false; sim.packed_enabled=false; sim.continuation_enabled=false;
    defer {sim.aot_enabled=flags[0];sim.regions_enabled=flags[1];sim.packed_enabled=flags[2];sim.continuation_enabled=flags[3];}
    return sim.eventDynamic(port,self.state);
}
// Keep event boundaries, including clearEvent and fired flags, per original port.
// On failure after execution starts, discard the entire session; no replay.
pub fn run(self: *Batch, ports: []const i32) Error![]const i32 {
    if (self.poisoned) return error.Poisoned;
    if (ports.len > 1000000) return error.BadBatch;
    for (ports) |p| if (p < 0 or @as(usize,@intCast(p)) >= self.sim.g.input_ports.len) return error.BadBatch;
    self.out.clearRetainingCapacity();
    errdefer self.poisoned = true;
    for (ports) |p| {
        const output = try self.isolatedEvent(p);
        try self.out.appendSlice(self.alloc,output);
    }
    return self.out.items;
}
// Like Sim.reset, does not rewind RNG. A poisoned instance must be destroyed.
pub fn reset(self: *Batch) void {
    if (self.poisoned) return;
    self.sim.reset(); self.state.reset(); self.out.clearRetainingCapacity();
}
