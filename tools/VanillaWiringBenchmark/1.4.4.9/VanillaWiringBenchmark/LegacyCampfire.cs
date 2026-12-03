// SPDX-License-Identifier: GPL-3.0-only
namespace VanillaWiringBenchmark;
// No hook or override: stable Terraria uses its own original campfire behavior.
internal static class LegacyCampfire
{
    internal const string Name = "native";
    internal const string Status = "campfire=native (Terraria 1.4.4.9; no override or counters)";
}
