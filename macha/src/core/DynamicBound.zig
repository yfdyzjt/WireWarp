//! SPDX-License-Identifier: GPL-3.0-only
//! DJ3c2a: local, headless graph-bound program loader. Caller owns an arena;
//! discard it on any failure. No integration with ordinary serve or live worlds.
const std = @import("std");
const util = @import("../util.zig");
const files = @import("../bridge/files.zig");
const compiler = @import("compiler.zig");
const Graph = @import("Graph.zig");
const Sim = @import("Sim.zig");
const D = @import("DynamicProgram.zig");
const Batch = @import("DynamicBatch.zig");
const R = util.Reader;
const max_bytes = 64 * 1024 * 1024;
const max_nodes = 1000000;
const magic = "WWDJC2A\x00";
const Pos = struct { x: i32, y: i32 };
const Output = struct { pos: Pos, kind: u8 };
pub const Bound = struct {
    graph: Graph,
    state: D.State,
    sim: Sim,
    batch: Batch,
    junctions: []const Pos,
};
fn digest(b: []const u8) [32]u8 {
    var h: [32]u8 = undefined;
    std.crypto.hash.sha2.Sha256.hash(b, &h, .{});
    return h;
}
// Parse bounded group slices BEFORE invoking the ordinary parsers, which assume
// local trusted exports. Require exact group lengths and nonnegative node IDs.
fn groups(comptime n: usize, b: []const u8) ![n-1][]const u8 {
    if (b.len > max_bytes) return error.BadBoundGraph;
    var r = R.init(b);
    if (try r.readU32() != util.MAGIC or try r.readU32() != util.FILE_VERSION) return error.BadBoundGraph;
    try r.skip(32);
    if (try r.readU32() != n) return error.BadBoundGraph;
    var offsets: [n]usize = undefined;
    for (&offsets) |*off| off.* = try r.readU32();
    if (offsets[0] != r.position() or offsets[n-1] != b.len) return error.BadBoundGraph;
    var result: [n-1][]const u8 = undefined;
    for (&result,0..) |*g,i| {
        if (offsets[i] > offsets[i+1] or offsets[i+1] > b.len) return error.BadBoundGraph;
        g.* = b[offsets[i]..offsets[i+1]];
    }
    return result;
}
fn preflightWiring(b: []const u8) !void {
    const gs = try groups(6,b);
    var total: usize = 0;
    for (gs) |g| {
        var r = R.init(g);
        const count: usize = try r.readU32();
        if (count > max_nodes-total or count > r.remaining()/9) return error.BadBoundGraph;
        total += count;
        for (0..count) |idx| {
            _ = try r.readU8();
            if (try r.readI32() != @as(i32,@intCast(total-count+idx))) return error.BadBoundGraph;
            const edges: usize = try r.readU32();
            if (edges > r.remaining()/4 or edges > max_nodes) return error.BadBoundGraph;
            for (0..edges) |_| if (try r.readI32() < 0) return error.BadBoundGraph;
        }
        if (r.remaining()!=0) return error.BadBoundGraph;
    }
}
fn pos(r: *R) !Pos {
    const p: Pos = .{.x=try r.readI32(), .y=try r.readI32()};
    if (p.x<0 or p.y<0 or p.x>100000 or p.y>100000) return error.BadBoundGraph;
    return p;
}
fn same(a: Pos,b: Pos) bool { return a.x==b.x and a.y==b.y; }
fn readIo(a: std.mem.Allocator,b: []const u8,w: *const files.WiringFile) ![]Output {
    const gs = try groups(8,b);
    var i = R.init(gs[0]);
    const count: usize = try i.readU32();
    if (count != w.input_ports.len or i.remaining()!=count*13) return error.BadBoundIo;
    const input_seen = try a.alloc(bool,count); @memset(input_seen,false);
    for (0..count) |_| {
        _ = try pos(&i);
        const id: usize = try i.readU32();
        const kind = try i.readU8();
        if (id>=count or input_seen[id] or kind==0 or kind!=w.input_ports[id].type_) return error.BadBoundIo;
        input_seen[id]=true;
    }
    var r = R.init(gs[1]);
    const outputs: usize = try r.readU32();
    if (outputs != w.output_ports.len or r.remaining()!=outputs*13) return error.BadBoundIo;
    const result = try a.alloc(Output,outputs);
    const seen = try a.alloc(bool,outputs); @memset(seen,false);
    for (0..outputs) |_| {
        const id: usize = try r.readU32();
        const p = try pos(&r);
        const kind = try r.readU8();
        if (id>=outputs or seen[id] or kind==0 or kind!=w.output_ports[id].type_) return error.BadBoundIo;
        seen[id]=true; result[id]=.{.pos=p,.kind=kind};
    }
    // This restricted candidate has no extra pump/teleporter/bulb data.
    // Validate the fixed-position groups before using the normal IO parser.
    for (gs[2..],0..) |g,k| {
        var q = R.init(g);
        const n: usize = try q.readU32();
        if (k<2) {
            if (n > max_nodes or q.remaining()!=12*n) return error.BadBoundIo;
        } else if (n!=0 or q.remaining()!=0) return error.BadBoundIo;
    }
    _ = try files.parseIo(a,b);
    return result;
}
// Program is trusted authored local data, not a signed/authenticated format.
// The raw digests bind both graph bytes and physical output mapping bytes.
pub fn load(a: std.mem.Allocator, wwir: []const u8, wwio: []const u8, bytes: []const u8, seed: u64) !*Bound {
    return loadInternal(a,wwir,wwio,bytes,seed,false);
}
// Explicit headless composed-graph path. Ordinary lanterns are legal here only
// when not mapped to a modeled shift; physical write isolation remains a
// separate frontend obligation. Never use this alone to authorize live routing.
pub fn loadComposed(a: std.mem.Allocator, wwir: []const u8, wwio: []const u8, bytes: []const u8, seed: u64) !*Bound {
    return loadInternal(a,wwir,wwio,bytes,seed,true);
}
fn loadInternal(a: std.mem.Allocator, wwir: []const u8, wwio: []const u8, bytes: []const u8, seed: u64, ordinary_lanterns: bool) !*Bound {
    if (bytes.len > max_bytes or wwir.len > max_bytes or wwio.len > max_bytes) return error.BadBoundProgram;
    var r = R.init(bytes);
    if (!std.mem.eql(u8,try r.readBytes(8),magic)) return error.BadBoundProgram;
    const wh = digest(wwir); const ih = digest(wwio);
    if (!std.mem.eql(u8,try r.readBytes(32),&wh) or !std.mem.eql(u8,try r.readBytes(32),&ih)) return error.GraphIdentityMismatch;
    try preflightWiring(wwir);
    const w = try files.parseWiring(a,wwir);
    const outputs = try readIo(a,wwio,&w);
    if (!std.mem.eql(u8,&w.hash,wwio[8..40])) return error.GraphIdentityMismatch;
    const result = try a.create(Bound);
    result.graph = try compiler.compile(a,&w);
    const jcount: usize = try r.readU32();
    const tcount: usize = try r.readU32();
    if (jcount==0 or jcount>max_nodes or jcount>r.remaining()/9 or tcount==0 or tcount>result.graph.wires.len) return error.BadBoundProgram;
    const initial = try a.alloc(u8,jcount);
    const junctions = try a.alloc(Pos,jcount);
    var unique: std.AutoHashMapUnmanaged(u64,void) = .empty;
    defer unique.deinit(a);
    for (junctions,initial) |*p,*s| {
        p.*=try pos(&r); s.*=try r.readU8();
        const key=(@as(u64,@intCast(p.x))<<32)|@as(u64,@intCast(p.y));
        const entry=try unique.getOrPut(a,key);
        if (entry.found_existing or (s.*!=1 and s.*!=2)) return error.BadBoundProgram;
    }
    // Same ordinary output ID may appear many times, but no graph wire may
    // invoke a lantern that is explicitly bound to a dynamic shift coordinate.
    for (result.graph.wires) |wire| for (wire.targets) |t| switch(t) {
        .output_port => |id| {
            const out=outputs[@intCast(id)];
            if(out.kind==36) {
                if(!ordinary_lanterns) return error.BadBoundProgram;
                const key=(@as(u64,@intCast(out.pos.x))<<32)|@as(u64,@intCast(out.pos.y+1));
                if(unique.contains(key)) return error.BadBoundProgram;
            }
        },
        else => {},
    };
    const tapes = try a.alloc(D.Tape,result.graph.wires.len); @memset(tapes,&.{});
    var total: usize = 0;
    for (0..tcount) |_| {
        const wire: usize = try r.readU32(); const n: usize = try r.readU32();
        if (wire>=tapes.len or tapes[wire].len!=0 or n==0 or n>max_nodes-total or n>r.remaining()/28) return error.BadBoundProgram;
        total+=n;
        const ops=try a.alloc(D.Op,n);
        tapes[wire]=ops;
        for (ops) |*o| {
            const tag=try r.readU32(); var v:[6]u32=undefined;
            for (&v) |*x| x.*=try r.readU32();
            const used: usize = switch(tag){0=>0,1,4,5,6,7=>1,2=>2,3=>6,else=>return error.BadBoundProgram};
            for (v[used..]) |x| if (x!=0) return error.BadBoundProgram;
            o.*=switch(tag){
                0=>.end,
                1=>blk:{if(v[0]>=outputs.len or outputs[v[0]].kind!=31) return error.BadBoundProgram; break :blk .{.target=.{.output_port=@intCast(v[0])}};},
                2=>blk:{
                    if(v[0]>=junctions.len or v[1]>=outputs.len) return error.BadBoundProgram;
                    const out=outputs[v[1]]; const j=junctions[v[0]];
                    if(out.kind!=36 or !same(.{.x=out.pos.x,.y=out.pos.y+1},j)) return error.BadBoundProgram;
                    break :blk .{.shift=.{.junction=v[0],.output=@intCast(v[1])}};
                },
                3=>blk:{if(v[1]>3) return error.BadBoundProgram;break :blk .{.route=.{.junction=v[0],.side=@intCast(v[1]),.exits=.{v[2],v[3],v[4],v[5]}}};},
                4=>.{.jump=v[0]},
                5,6=>blk:{
                    if(v[0]>=result.graph.lamps.len) return error.BadBoundProgram;
                    const c=result.graph.gates[result.graph.lamps[v[0]].gate].class;
                    const fault=c==.fault_1 or c==.fault_n;
                    if(fault!=(tag==6)) return error.BadBoundProgram;
                    break :blk .{.target=if(fault) .{.lamp_on_fault=v[0]} else .{.lamp=v[0]}};
                },
                7=>.{.target=.{.fault_gate=v[0]}},
                else=>unreachable,
            };
        }
    }
    if(r.remaining()!=0) return error.BadBoundProgram;
    // State.init checks graph IDs, empty replacement wires, forward branches and end markers.
    result.state=try D.State.init(a,&result.graph,tapes,initial);
    result.sim=try Sim.init(a,&result.graph,seed);
    result.batch=Batch.init(a,&result.sim,&result.state);
    result.junctions=junctions;
    return result;
}
