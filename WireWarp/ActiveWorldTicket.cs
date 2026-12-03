// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using WireWarp.Frontend.Shared;

namespace WireWarp.Frontend.tModLoader;

// Startup-only metadata, not an IPC message or part of the simulation.
internal static class ActiveWorldTicket
{
    private static string? ticket;
    private static string? generation;
    internal static void OnState(string state)
    {
        try
        {
            if (state == "closed") { Clear(); return; }
            if (state == "preparing")
            {
                Clear();
                if (Main.netMode != NetmodeID.SinglePlayer || Main.ActiveWorldFileData.IsCloudSave) return;
                generation = Guid.NewGuid().ToString("N");
                ticket = Path.Combine(Path.GetTempPath(), "WireWarp-active-v042-" + Environment.ProcessId + ".json");
            }
            if (ticket == null) return;
            using var process = Process.GetCurrentProcess();
            var data = JsonSerializer.Serialize(new {
                version = 1, pid = Environment.ProcessId,
                started = process.StartTime.ToUniversalTime().ToFileTimeUtc().ToString(CultureInfo.InvariantCulture),
                world = Path.GetFullPath(Path.ChangeExtension(Access.Instance.WorldPathName, null)),
                generation, state
            });
            File.WriteAllText(ticket + ".tmp", data);
            File.Move(ticket + ".tmp", ticket, true);
        }
        catch (Exception e)
        {
            Clear();
            // Metadata failure must not disable the existing manual setup path.
            try { Runtime.DiagnosticSink?.Invoke("Automatic world selection unavailable: " + e.Message); } catch { }
        }
    }
    internal static void Clear()
    {
        var path = ticket;
        ticket = null;
        generation = null;
        if (path == null) return;
        foreach (var name in new[] { path, path + ".tmp" })
        {
            try { File.Delete(name); } catch { /* best effort; process identity guards stale files */ }
        }
    }
}
