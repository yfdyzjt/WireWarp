//! SPDX-License-Identifier: GPL-3.0-only
//! Headless ordinary frame payload adapter for graph-bound mixed scheduling.
//! No change to serve or live routing. Callers must prove physical ownership.
const std=@import("std");
const util=@import("../util.zig");
const Bound=@import("../core/DynamicBound.zig").Bound;
const Session=@import("Session.zig");
const protocol=@import("protocol.zig");
const max_events=1000000;
const Frame=@This();
alloc:std.mem.Allocator,
bound:*Bound,
ports:std.ArrayList(i32)=.empty,
encoded:std.ArrayList(u8)=.empty,
pairs:std.ArrayList(u64)=.empty,
poisoned:bool=false,
pub fn init(a:std.mem.Allocator,b:*Bound) !Frame {
    if(b.batch.isolated_ports==null or b.batch.poisoned) return error.UnprovenIsolation;
    return .{.alloc=a,.bound=b};
}
pub fn deinit(self:*Frame) void {
    self.ports.deinit(self.alloc);self.encoded.deinit(self.alloc);self.pairs.deinit(self.alloc);
}
// Parse and validate the entire frame before the first logical mutation.
// The normal frame transport uses byte run + i64 tick + i32 run count +
// (i32 input port, i32 repeat count). Exact lengths and bounds are enforced.
pub fn execute(self:*Frame,body:[]const u8,compact:bool) ![]const u8 {
    if(self.poisoned or self.bound.batch.poisoned)return error.Poisoned;
    var r=util.Reader.init(body);
    const run=try r.readU8();if(run>1)return error.BadFrame;
    _=try r.readI64();
    const count=try r.readI32();
    if(count<0 or count>max_events or r.remaining()!=@as(usize,@intCast(count))*8)return error.BadFrame;
    self.ports.clearRetainingCapacity();
    for(0..@as(usize,@intCast(count))) |_| {
        const id=try r.readI32();const repeats=try r.readI32();
        if(id<0 or @as(usize,@intCast(id))>=self.bound.graph.input_ports.len or repeats<=0)return error.BadFrame;
        const n:usize=@intCast(repeats);
        if(n>max_events-self.ports.items.len)return error.BadFrame;
        try self.ports.ensureUnusedCapacity(self.alloc,n);
        for(0..n) |_| self.ports.appendAssumeCapacity(id);
    }
    if(run==0 and self.ports.items.len!=0)return error.BadFrame;
    // After execution begins, errors invalidate the entire frame/session. Do not
    // allow the caller to retry a partially executed pulse sequence.
    errdefer self.poisoned=true;
    const ids=try self.bound.batch.run(self.ports.items);
    if(compact and try Session.packOutputsCompact(self.alloc,&self.encoded,ids))return self.encoded.items;
    try Session.packOutputsRle(self.alloc,&self.encoded,&self.pairs,ids);
    if(self.encoded.items.len>protocol.max_body_len-9)return error.OutputLimit;
    return self.encoded.items;
}
