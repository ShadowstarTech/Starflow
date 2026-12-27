using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;

namespace Starflow;

// Stacks is how many the icon can count, 1 for one that doesn't.
internal sealed record StatusIcon(int Icon, string Name, int Stacks);

// Icons and effects for Moodles, and the small icons on nameplates.
internal static partial class GameData
{
    private static List<StatusIcon>? statusIcons;
    private static List<string>? statusEffects;
    private static List<(uint Icon, string Name)>? plateIcons;

    public static IReadOnlyList<StatusIcon> StatusIcons => statusIcons ??= Plugin.DataManager.GetExcelSheet<Status>()
        .Where(s => s.Icon >= MadeMoodles.FirstIcon && !s.Name.IsEmpty).GroupBy(s => s.Icon)
        .Select(g => new StatusIcon((int)g.Key, g.First().Name.ToString(), Math.Max(1, g.Max(s => (int)s.MaxStacks)))).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public static IReadOnlyList<string> StatusEffects => statusEffects ??= Plugin.DataManager.GetExcelSheet<Status>()
        .Select(s => s.HitEffect.ValueNullable?.Location.ValueNullable?.Location.ExtractText() ?? string.Empty).Where(p => p.Length > 0).Distinct().Order(StringComparer.Ordinal).ToList();

    public static IReadOnlyList<(uint Icon, string Name)> PlateIcons => plateIcons ??= Plugin.DataManager.GetExcelSheet<OnlineStatus>()
        .Where(s => s.Icon > 0 && !s.Name.IsEmpty).Select(s => (s.Icon, Name: s.Name.ToString())).DistinctBy(s => s.Icon).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
}
