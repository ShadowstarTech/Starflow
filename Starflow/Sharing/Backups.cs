using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Starflow;

// A copy of every flow, once a day and before a restore, in the plugin's own config folder.
// The files are flows as JSON, so Import reads them too.
internal static class Backups
{
    public sealed record Entry(string Path, DateTime At, bool Daily, long Size);

    private static DateTime lastDay;

    public static string Folder => Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "backups");

    // Called on load and as the day changes. The first copy of a day is kept as it was.
    public static void Daily(Configuration cfg)
    {
        var today = DateTime.Today;
        if (lastDay == today) return;
        lastDay = today;
        if (cfg.Flows.Count == 0) return;
        var path = Path.Combine(Folder, BackupNames.Daily(today));
        if (!File.Exists(path)) Write(cfg, path, out _);
    }

    public static bool Now(Configuration cfg, out string message)
    {
        var ok = Write(cfg, Path.Combine(Folder, BackupNames.Extra(DateTime.Now)), out message);
        if (ok) message = $"Backed up {cfg.Flows.Count} flow{(cfg.Flows.Count == 1 ? string.Empty : "s")}.";
        return ok;
    }

    private static bool Write(Configuration cfg, string path, out string error)
    {
        error = string.Empty;
        try
        {
            Directory.CreateDirectory(Folder);
            // Written next to it first, so a crash half way does not leave a broken backup.
            var temp = path + ".tmp";
            File.WriteAllText(temp, Share.All(cfg.Flows));
            File.Move(temp, path, true);
            foreach (var old in BackupNames.Old(Directory.GetFiles(Folder).Select(f => Path.GetFileName(f)))) File.Delete(Path.Combine(Folder, old));
            return true;
        }
        catch (Exception ex)
        {
            error = "Could not write the backup: " + ex.Message;
            Plugin.Log.Warning(ex, "Backup failed");
            return false;
        }
    }

    public static List<Entry> List()
    {
        try
        {
            if (!Directory.Exists(Folder)) return [];
            return new DirectoryInfo(Folder).GetFiles()
                .Select(f => BackupNames.TryRead(f.Name, out var at, out var daily) ? new Entry(f.FullName, at, daily, f.Length) : null)
                .Where(e => e is not null).Select(e => e!).OrderByDescending(e => e.At).ToList();
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Backup list failed");
            return [];
        }
    }

    public static bool TryRead(Entry entry, out List<FlowItem> flows, out string error)
    {
        flows = [];
        try { return Share.TryRead(File.ReadAllText(entry.Path), out flows, out error); }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
