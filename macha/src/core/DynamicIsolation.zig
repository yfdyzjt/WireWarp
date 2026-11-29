//! SPDX-License-Identifier: GPL-3.0-only
//! Conservative mixed-mode proof. A dynamic-root event must be output-only;
//! no gate may directly emit into a tape. By induction, a static-root event
//! can never reach a tape, including through arbitrary gate feedback.
//! Any unsupported topology disables mixed AOT for the entire session.
const std = @import("std");
const Graph = @import("Graph.zig");
const D = @import("DynamicProgram.zig");
fn outputOnly(t: Graph.Target) bool {
    return switch(t) { .output_port => true, else => false };
}
pub fn classify(a: std.mem.Allocator, g: *const Graph, d: *const D.State) !?[]bool {
    if (d.graph != g or d.tapes.len != g.wires.len) return null;
    for (d.tapes) |tape| for (tape) |op| switch(op) {
        .target => |t| if (!outputOnly(t)) return null,
        else => {},
    };
    // Every gate wave (including a feedback edge) emits only through these
    // fanouts. Reject even unreachable gate->tape edges, conservatively.
    for (g.gates) |gate| for (gate.wires) |w| {
        if (w>=d.tapes.len or d.tapes[w].len!=0) return null;
    };
    const ports = try a.alloc(bool,g.input_ports.len);
    errdefer a.free(ports);
    for (g.input_ports,ports) |p,*dynamic| {
        dynamic.*=false;
        for (p.wires) |w| {
            if (w>=d.tapes.len) { a.free(ports); return null; }
            if (d.tapes[w].len!=0) dynamic.*=true;
        }
        if (dynamic.*) for (p.wires) |w| for (g.wires[w].targets) |t| {
            if (!outputOnly(t)) { a.free(ports); return null; }
        };
    }
    return ports;
}
