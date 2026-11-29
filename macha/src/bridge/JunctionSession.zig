//! SPDX-License-Identifier: GPL-3.0-only
//! Optional state attached to the normal Session. No separate pipe or runner.
const std = @import("std");
const files = @import("files.zig");
const protocol = @import("protocol.zig");
const B = @import("../core/DynamicBound.zig");
const Frame = @import("MixedFrames.zig");
const Sim = @import("../core/Sim.zig");
const J = @This();
const limit = 64 * 1024 * 1024;
alloc: std.mem.Allocator,
arena: std.heap.ArenaAllocator,
frame: Frame,
mode: []const u8,
started: bool = false,
poisoned: bool = false,
digest: [32]u8 = undefined,
fn hex(d: [32]u8) [64]u8 {
    const digits = "0123456789abcdef";
    var out: [64]u8 = undefined;
    for (d, 0..) |v,i| {
        out[2*i] = digits[v >> 4]; out[2*i+1] = digits[v & 15];
    }
    return out;
}
fn readPart(io: std.Io, a: std.mem.Allocator, path: []const u8, ext: []const u8) ![]u8 {
    return try std.Io.Dir.cwd().readFileAlloc(io,try files.withExt(a,path,ext),a,.limited(limit));
}
pub fn open(io: std.Io,a: std.mem.Allocator,world_hash: [32]u8,path: []const u8) !*J {
    if (path.len == 0) return error.BadSyncBody;
    const self = try a.create(J);
    errdefer a.destroy(self);
    self.* = .{.alloc=a,.arena=std.heap.ArenaAllocator.init(a),.frame=undefined,.mode=undefined};
    errdefer self.arena.deinit();
    const wa=self.arena.allocator();
    const graph=try readPart(io,wa,path,"wwir");
    const map=try readPart(io,wa,path,"wwio");
    const program=try readPart(io,wa,path,"wwdp");
    if (graph.len<40 or !std.mem.eql(u8,graph[8..40],&world_hash)) return error.BadSyncBody;
    const seed: u64 = @truncate(@as(u96,@bitCast(std.Io.Clock.now(.awake,io).nanoseconds)));
    const b=try B.loadComposed(wa,graph,map,program,seed);
    std.crypto.hash.sha2.Sha256.hash(graph,&self.digest,.{});
    if (Sim.compiled_specialization and !std.mem.eql(u8,&self.digest,&Sim.compiled_digest)) return error.GraphIdentityMismatch;
    try b.batch.prepareIsolation(graph,.auto);
    const ports=b.batch.isolated_ports orelse return error.UnprovenIsolation;
    var has_static=false;
    for (ports) |p| { if (!p) has_static=true; }
    // Setup always builds graph-matched V4.1. A module-only world needs no static AOT.
    if (has_static and Sim.compiled_specialization and !b.batch.mixed_aot) return error.MixedAotUnavailable;
    self.mode=if(b.batch.mixed_aot and b.sim.continuation_enabled) "WW43:mixed-v4.1" else if(b.batch.mixed_aot and b.sim.packed_enabled) "WW43:mixed-v4.0" else "WW43:junction-generic";
    self.frame=try Frame.init(a,b);
    const loaded=hex(self.digest); const compiled=hex(Sim.compiled_digest);
    std.debug.print("loaded graph SHA-256: {s}\n",.{&loaded});
    if (Sim.compiled_specialization) std.debug.print("compiled graph SHA-256: {s}\n",.{&compiled});
    std.debug.print("backend execution: {s}\n",.{self.mode[5..]});
    return self;
}
pub fn dispatch(self:*J,t:protocol.Tag,body:[]const u8) ![]const u8 {
    if(self.poisoned) return error.Poisoned;
    switch(t) {
        .startup=>{ if(self.started or body.len!=0)return error.BadStartup; self.started=true; return "WW38:compact16"; },
        .frame,.frame_compact=>{ if(!self.started)return error.BadStartup; return self.frame.execute(body,t==.frame_compact); },
        .mixed_digest=>{ if(body.len!=0)return error.BadDigest; std.crypto.hash.sha2.Sha256.hash(self.frame.bound.state.frames,&self.digest,.{}); return &self.digest; },
        else=>return error.BadTag,
    }
}
pub fn close(self:*J) void {
    const a=self.alloc;
    self.frame.deinit(); self.arena.deinit(); a.destroy(self);
    std.debug.print("JunctionGate session closed; authoritative state discarded.\n",.{});
}
