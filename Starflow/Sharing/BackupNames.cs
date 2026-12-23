using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Starflow;

// Backup file names, and which old ones to clear out. Files are named flows-2026-12-23.json, or
// flows-2026-12-23-184502.json for one made by hand or before a restore.
public static class BackupNames
{
    public const int KeepDaily = 14;
    public const int KeepExtra = 10;
    private const string Start = "flows-";
    private const string End = ".json";

    public static string Daily(DateTime day) => Start + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + End;

    public static string Extra(DateTime at) => Start + at.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + End;

    public static bool TryRead(string name, out DateTime at, out bool daily)
    {
        at = default;
        daily = false;
        if (!name.StartsWith(Start, StringComparison.Ordinal) || !name.EndsWith(End, StringComparison.Ordinal)) return false;
        var middle = name[Start.Length..^End.Length];
        daily = middle.Length == 10;
        return DateTime.TryParseExact(middle, daily ? "yyyy-MM-dd" : "yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at);
    }

    // Only files with a backup's name are ever listed.
    public static List<string> Old(IEnumerable<string> names)
    {
        var known = names.Select(n => (Name: n, Ok: TryRead(n, out var at, out var daily), At: at, Daily: daily)).Where(n => n.Ok).ToList();
        return [.. known.Where(n => n.Daily).OrderByDescending(n => n.At).Skip(KeepDaily).Select(n => n.Name),
            .. known.Where(n => !n.Daily).OrderByDescending(n => n.At).Skip(KeepExtra).Select(n => n.Name)];
    }
}
