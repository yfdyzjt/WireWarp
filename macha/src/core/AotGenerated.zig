// Generated event plans; no per-node specialization.
const std = @import("std");
pub const enabled = true;
pub const fused = true;
pub const regions = true;
pub const lazy_controls = true;
pub const compact_regions = true;
pub const direct_regions = true;
pub const mask_cap: usize = 2048;
pub const mask_allow: []const usize = &.{};
pub const digest: [32]u8 = .{ 220, 95, 183, 90, 141, 12, 140, 153, 166, 100, 197, 0, 210, 40, 178, 181, 154, 6, 238, 33, 56, 136, 179, 39, 144, 100, 52, 49, 200, 32, 77, 82 };
pub fn trip(_: anytype, _: usize) std.mem.Allocator.Error!bool { return false; }
pub fn evaluate(_: anytype, _: usize) ?bool { return null; }
fn apply(self: anytype, lamps: []const usize, gates: []const usize, outputs: []const i32) std.mem.Allocator.Error!bool {
    try self.out.appendSlice(self.alloc, outputs);
    for (lamps, gates) |li, gi| {
        self.g.lamps[li].on = !self.g.lamps[li].on;
        self.gate_state[gi] = !self.gate_state[gi];
    }
    self.checks += @as(u64, @intCast(gates.len));
    return true;
}
pub fn event(self: anytype, port: i32) std.mem.Allocator.Error!bool {
    switch (port) {
        0 => return apply(self, &.{}, &.{}, &.{0, 1, 2, 3, 4, 5, 6, 7}),
        1 => return apply(self, &.{}, &.{}, &.{4, 5, 6, 7, 0, 1, 2, 3, 0, 1, 2, 3}),
        2 => return apply(self, &.{}, &.{}, &.{8, 9}),
        3 => return apply(self, &.{}, &.{}, &.{10, 11}),
        4 => return apply(self, &.{}, &.{}, &.{12, 13}),
        5 => return apply(self, &.{}, &.{}, &.{14, 15}),
        6 => return apply(self, &.{}, &.{}, &.{16, 17}),
        7 => return apply(self, &.{}, &.{}, &.{18, 19}),
        8 => return apply(self, &.{}, &.{}, &.{20, 21, 22, 23, 24, 25, 26, 27}),
        9 => return apply(self, &.{}, &.{}, &.{24, 25, 26, 27, 20, 21, 22, 23, 20, 21, 22, 23}),
        10 => return apply(self, &.{}, &.{}, &.{28, 29}),
        11 => return apply(self, &.{}, &.{}, &.{30, 31}),
        12 => return apply(self, &.{}, &.{}, &.{32, 33}),
        13 => return apply(self, &.{}, &.{}, &.{34, 35}),
        14 => return apply(self, &.{}, &.{}, &.{36, 37}),
        15 => return apply(self, &.{}, &.{}, &.{38, 39}),
        16 => return apply(self, &.{}, &.{}, &.{40, 41, 42, 43, 44, 45, 46, 47}),
        17 => return apply(self, &.{}, &.{}, &.{44, 45, 46, 47, 40, 41, 42, 43, 40, 41, 42, 43}),
        18 => return apply(self, &.{}, &.{}, &.{48, 49}),
        19 => return apply(self, &.{}, &.{}, &.{49, 48, 48}),
        20 => return apply(self, &.{}, &.{}, &.{50, 51}),
        21 => return apply(self, &.{}, &.{}, &.{51, 50, 50}),
        22 => return apply(self, &.{}, &.{}, &.{52, 53, 54, 55, 56, 57, 58, 59}),
        23 => return apply(self, &.{}, &.{}, &.{56, 57, 58, 59, 52, 53, 54, 55, 52, 53, 54, 55}),
        24 => return apply(self, &.{}, &.{}, &.{60, 61, 62, 63}),
        25 => return apply(self, &.{}, &.{}, &.{62, 63, 60, 61, 60, 61}),
        26 => return apply(self, &.{}, &.{}, &.{64, 65, 66, 67}),
        27 => return apply(self, &.{}, &.{}, &.{66, 67, 64, 65, 64, 65}),
        28 => return apply(self, &.{}, &.{}, &.{68, 69, 70, 71, 72, 73, 74, 75}),
        29 => return apply(self, &.{}, &.{}, &.{72, 73, 74, 75, 68, 69, 70, 71, 68, 69, 70, 71}),
        30 => return apply(self, &.{}, &.{}, &.{76, 77}),
        31 => return apply(self, &.{}, &.{}, &.{78, 79}),
        32 => return apply(self, &.{}, &.{}, &.{80, 81}),
        33 => return apply(self, &.{}, &.{}, &.{82, 83}),
        34 => return apply(self, &.{}, &.{}, &.{84, 85}),
        35 => return apply(self, &.{}, &.{}, &.{86, 87}),
        36 => return apply(self, &.{}, &.{}, &.{88, 89}),
        37 => return apply(self, &.{}, &.{}, &.{90, 91}),
        38 => return apply(self, &.{}, &.{}, &.{92, 93}),
        39 => return apply(self, &.{}, &.{}, &.{94, 95}),
        40 => return apply(self, &.{}, &.{}, &.{96, 97}),
        41 => return apply(self, &.{}, &.{}, &.{98, 99}),
        42 => return apply(self, &.{}, &.{}, &.{100, 101}),
        43 => return apply(self, &.{}, &.{}, &.{102, 103}),
        44 => return apply(self, &.{}, &.{}, &.{104, 105}),
        45 => return apply(self, &.{}, &.{}, &.{106, 107}),
        46 => return apply(self, &.{}, &.{}, &.{108, 109}),
        47 => return apply(self, &.{}, &.{}, &.{110, 111}),
        48 => return apply(self, &.{}, &.{}, &.{112, 113}),
        49 => return apply(self, &.{}, &.{}, &.{114, 115}),
        50 => return apply(self, &.{}, &.{}, &.{116, 117}),
        51 => return apply(self, &.{}, &.{}, &.{118, 119}),
        52 => return apply(self, &.{}, &.{}, &.{120, 121}),
        53 => return apply(self, &.{}, &.{}, &.{122, 123}),
        54 => return apply(self, &.{}, &.{}, &.{124, 125, 126, 127, 128, 129, 130, 131}),
        55 => return apply(self, &.{}, &.{}, &.{128, 129, 130, 131, 124, 125, 126, 127, 124, 125, 126, 127}),
        56 => return apply(self, &.{}, &.{}, &.{132, 133}),
        57 => return apply(self, &.{}, &.{}, &.{134, 135}),
        58 => return apply(self, &.{}, &.{}, &.{136, 137}),
        59 => return apply(self, &.{}, &.{}, &.{138, 139}),
        60 => return apply(self, &.{}, &.{}, &.{140, 141}),
        61 => return apply(self, &.{}, &.{}, &.{142, 143}),
        62 => return apply(self, &.{}, &.{}, &.{144, 145, 146, 147, 148, 149, 150, 151}),
        63 => return apply(self, &.{}, &.{}, &.{148, 149, 150, 151, 144, 145, 146, 147, 144, 145, 146, 147}),
        64 => return apply(self, &.{}, &.{}, &.{152, 153}),
        65 => return apply(self, &.{}, &.{}, &.{154, 155}),
        66 => return apply(self, &.{}, &.{}, &.{156, 157}),
        67 => return apply(self, &.{}, &.{}, &.{158, 159}),
        68 => return apply(self, &.{}, &.{}, &.{160, 161}),
        69 => return apply(self, &.{}, &.{}, &.{162, 163}),
        70 => return apply(self, &.{}, &.{}, &.{164, 165, 166, 167}),
        71 => return apply(self, &.{}, &.{}, &.{168, 169}),
        72 => return apply(self, &.{}, &.{}, &.{170, 171}),
        73 => return apply(self, &.{}, &.{}, &.{172, 173}),
        74 => return apply(self, &.{}, &.{}, &.{174, 175, 176, 177}),
        75 => return apply(self, &.{}, &.{}, &.{174, 175, 176, 177}),
        76 => return apply(self, &.{}, &.{}, &.{178, 179, 180, 181}),
        77 => return apply(self, &.{}, &.{}, &.{182, 183}),
        78 => return apply(self, &.{}, &.{}, &.{184, 185}),
        79 => return apply(self, &.{}, &.{}, &.{186, 187}),
        80 => return apply(self, &.{}, &.{}, &.{188, 189, 190, 191}),
        81 => return apply(self, &.{}, &.{}, &.{}),
        82 => return apply(self, &.{}, &.{}, &.{}),
        83 => return apply(self, &.{}, &.{}, &.{}),
        84 => return apply(self, &.{}, &.{}, &.{}),
        85 => return apply(self, &.{}, &.{}, &.{}),
        86 => return apply(self, &.{}, &.{}, &.{}),
        87 => return apply(self, &.{}, &.{}, &.{}),
        88 => return apply(self, &.{}, &.{}, &.{}),
        89 => return apply(self, &.{}, &.{}, &.{}),
        90 => return apply(self, &.{}, &.{}, &.{}),
        91 => return apply(self, &.{}, &.{}, &.{}),
        92 => return apply(self, &.{}, &.{}, &.{}),
        93 => return apply(self, &.{}, &.{}, &.{}),
        94 => return apply(self, &.{}, &.{}, &.{}),
        95 => return apply(self, &.{}, &.{}, &.{}),
        96 => return apply(self, &.{}, &.{}, &.{}),
        97 => return apply(self, &.{}, &.{}, &.{}),
        else => return false,
    }
}

pub const profiling_release = true;

pub const fast_wires = true;

pub const packed_gates = true;

pub const continuations = true;
