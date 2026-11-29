//! SPDX-License-Identifier: GPL-3.0-only
//! Headless synthetic matrix and disjoint ordinary gate workload. Not a game
//! measurement. The same trace/seed/serialized graph is used for every mode.
const std=@import("std");
const macha=@import("macha");
const B=macha.DynamicBound;
const C:usize=120;
const R:usize=22;
const seed:u64=0xC0FFEE;
const Data=struct {w:[]const u8,i:[]const u8,p:[]const u8};
const Mode=enum { generic, isolated_generic, mixed_v40, mixed_v41, ordinary_v41 };
const names=[_] []const u8{"dynamic-generic","isolated-generic","mixed-v4.0","mixed-v4.1","ordinary-v4.1"};
fn open(a:std.mem.Allocator,d:Data,mode:Mode) !*B.Bound {
    const b=try B.load(a,d.w,d.i,d.p,seed);
    if(b.graph.input_ports.len!=2*C+2 or b.state.frames.len!=C*R)return error.BadSyntheticFixture;
    switch(mode) {
        .generic=>{},
        .isolated_generic=>try b.batch.prepareIsolation(d.w,.generic),
        .mixed_v40=>try b.batch.prepareIsolation(d.w,.v40),
        .mixed_v41=>try b.batch.prepareIsolation(d.w,.auto),
        .ordinary_v41=>{if(!b.sim.enableAotV41(d.w))return error.NoMatchingAot;},
    }
    if(mode==.isolated_generic or mode==.mixed_v40 or mode==.mixed_v41) {
        const ports=b.batch.isolated_ports orelse return error.IsolationRejected;
        for(ports,0..) |p,i| if(p!=(i<2*C))return error.WrongIsolation;
    }
    if(mode==.mixed_v40 and (!b.batch.mixed_aot or !b.sim.packed_enabled or b.sim.continuation_enabled))return error.WrongAotMode;
    if(mode==.mixed_v41 and (!b.batch.mixed_aot or !b.sim.continuation_enabled))return error.WrongAotMode;
    return b;
}
fn execute(b:*B.Bound,mode:Mode,p:i32) ![]const i32 {
    if(mode==.ordinary_v41) {
        if(p<@as(i32,@intCast(2*C)))return error.BadStaticTrace;
        return b.sim.event(p);
    }
    return b.batch.run(&.{p});
}
fn verify(d:Data,trace:[]const i32,mode:Mode) !void {
    var arena=std.heap.ArenaAllocator.init(std.heap.page_allocator);defer arena.deinit();const a=arena.allocator();
    const ref=try open(a,d,.generic);const fast=try open(a,d,mode);
    var state=[_]bool{false}**C;
    for(trace) |p| {
        const x=try execute(ref,.generic,p);const y=try execute(fast,mode,p);
        if(!std.mem.eql(i32,x,y) or !std.mem.eql(u8,ref.state.frames,fast.state.frames) or !std.mem.eql(bool,ref.sim.gate_state,fast.sim.gate_state) or !std.mem.eql(u32,ref.sim.fault_hits,fast.sim.fault_hits) or ref.sim.checks!=fast.sim.checks or ref.sim.events!=fast.sim.events)return error.ParityMismatch;
        for(ref.graph.lamps,fast.graph.lamps) |l,m| if(l.on!=m.on)return error.LampMismatch;
        const port:usize=@intCast(p);
        if(port<2*C) {
            const col=port%C;
            if(port<C){state[col]=!state[col];if(x.len!=R)return error.OracleMismatch;}
            else if(x.len!=3*R)return error.OracleMismatch;
            for(0..R) |j| {
                const id=col*R+j;const base:i32=@intCast(7*id);
                if(ref.state.frames[id]!=@as(u8,if(state[col]) 2 else 1))return error.OracleMismatch;
                if (port < C) {
                    if (x[j] != base) return error.OracleMismatch;
                } else {
                    for (0..3) |k| {
                        const expected = base + @as(i32, @intCast(k)) + @as(i32, if (state[col]) 1 else 4);
                        if (x[3*j+k] != expected) return error.OracleMismatch;
                    }
                }
            }
        }
    }
    if(ref.sim.rng.int(u64)!=fast.sim.rng.int(u64))return error.RngMismatch;
    std.debug.print("PARITY PASS {s}: {d} events, ordered outputs, full state, gate checks, next RNG; independent synthetic column oracle.\n",.{names[@intFromEnum(mode)],trace.len});
}
const Result=struct {ns:i96,outputs:u64,checks:u64,shifts:u64,routes:u64};
fn measure(io:std.Io,d:Data,trace:[]const i32,mode:Mode) !Result {
    var arena=std.heap.ArenaAllocator.init(std.heap.page_allocator);defer arena.deinit();const b=try open(arena.allocator(),d,mode);
    // Preallocate maximum output size for the synthetic workload to exclude
    // first-use growth. No warm events alter the measured initial state/RNG.
    try b.batch.out.ensureTotalCapacity(b.batch.alloc,1024);
    try b.sim.out.ensureTotalCapacity(b.sim.alloc,1024);
    var outputs:u64=0;
    const start=std.Io.Clock.now(.awake,io);
    for(trace) |p| outputs+=@intCast((try execute(b,mode,p)).len);
    const end=std.Io.Clock.now(.awake,io);
    return .{.ns=end.nanoseconds-start.nanoseconds,.outputs=outputs,.checks=b.sim.checks,.shifts=b.state.shifts,.routes=b.state.routes};
}
fn digestHex(digest: [32]u8) [64]u8 {
    const digits = "0123456789abcdef";
    var result: [64]u8 = undefined;
    for (digest, 0..) |b, i| {
        result[i * 2] = digits[b >> 4];
        result[i * 2 + 1] = digits[b & 15];
    }
    return result;
}

pub fn main(init:std.process.Init) !void {
    const a=init.arena.allocator();const io=init.io;const args=try init.minimal.args.toSlice(a);
    if(args.len<2 or args.len>4)return error.BadArgs;
    const events=if(args.len>2) try std.fmt.parseInt(usize,args[2],10) else 100000;
    const rounds=if(args.len>3) try std.fmt.parseInt(usize,args[3],10) else 7;
    if(events==0 or events>1000000 or rounds==0 or rounds>20)return error.BadArgs;
    const d:Data=.{
        .w=try std.Io.Dir.cwd().readFileAlloc(io,try macha.files.withExt(a,args[1],"wwir"),a,.unlimited),
        .i=try std.Io.Dir.cwd().readFileAlloc(io,try macha.files.withExt(a,args[1],"wwio"),a,.unlimited),
        .p=try std.Io.Dir.cwd().readFileAlloc(io,try macha.files.withExt(a,args[1],"wwdp"),a,.unlimited),
    };
    // Verify mismatch is explicitly generic, not silently specialized.
    {var arena=std.heap.ArenaAllocator.init(a);defer arena.deinit();const t=arena.allocator();
        const b=try B.load(t,d.w,d.i,d.p,seed);const wrong=try t.dupe(u8,d.w);wrong[8]^=1;
        try b.batch.prepareIsolation(wrong,.auto);if(b.batch.mixed_aot or b.sim.aot_enabled)return error.AotHashGuardFailed;}
    var hash:[32]u8=undefined;std.crypto.hash.sha2.Sha256.hash(d.w,&hash,.{});
    if(!std.mem.eql(u8,&hash,&macha.Sim.compiled_digest))return error.NoMatchingAot;
    const hash_hex = digestHex(hash);
    std.debug.print("COMPILED/LOADED graph SHA-256 match: {s}; synthetic only.\n", .{&hash_hex});
    const trace=try a.alloc(i32,events);var rng=std.Random.DefaultPrng.init(430);const random=rng.random();
    const workloads=[_] []const u8{"matrix","mixed","static"};
    for(workloads,0..) |work,k| {
        for(trace) |*p| {
            const col=random.uintLessThan(u32,@intCast(C));
            p.*=switch(k){0=>@intCast(col+(if(random.uintLessThan(u32,2)==0) @as(u32,@intCast(C)) else 0)),1=>if(random.uintLessThan(u32,4)==0) @intCast(@as(u32,@intCast(2*C))+random.uintLessThan(u32,2)) else @intCast(col+(if(random.uintLessThan(u32,2)==0) @as(u32,@intCast(C)) else 0)),else=>@intCast(@as(u32,@intCast(2*C))+random.uintLessThan(u32,2))};
        }
        const modes:usize=if(k==2) 5 else 4;
        for(1..modes) |m| try verify(d,trace,@enumFromInt(m));
        for(0..modes) |m| _=try measure(io,d,trace[0..@min(events,10000)],@enumFromInt(m));
        std.debug.print("workload,mode,round,events,elapsed_ns,ns_per_event,outputs,checks,shifts,routes\n",.{});
        for (0..rounds) |r| {
            for (0..modes) |j| {
                const m=(r+j)%modes;const result=try measure(io,d,trace,@enumFromInt(m));
                std.debug.print("{s},{s},{d},{d},{d},{d},{d},{d},{d},{d}\n",.{work,names[m],r+1,events,result.ns,@divTrunc(result.ns,@as(i96,@intCast(events))),result.outputs,result.checks,result.shifts,result.routes});
            }
        }
    }
}
