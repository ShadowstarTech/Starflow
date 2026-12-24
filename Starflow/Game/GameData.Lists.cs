using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;

namespace Starflow;

// Rows for the list box, read from the game's sheets once. Each one is what a card can list.
internal static partial class GameData
{
    private static readonly string[] ZoneKinds = ["Housing", "Inns", "Dungeons", "Trials", "Raids", "Alliance Raids", "Deep Dungeons", "Field Operations", "Gold Saucer", "PvP"];
    private const string Towns = "Towns";
    private const string OtherZones = "Other";

    private static Dictionary<uint, string>? zoneNames;
    private static Dictionary<string, uint>? zoneKeys;
    private static List<ListItem>? zones;
    private static List<ListItem>? worlds;
    private static List<ListItem>? effects;
    private static List<ListItem>? weatherRows;
    private static List<ListItem>? statusRows;
    private static List<ListItem>? jobRows;

    public static readonly IReadOnlyList<ListItem> PlaceRows = Catalog.Places.Select(p => new ListItem(p, CardTable.Spaced(p))).ToList();

    public static readonly IReadOnlyList<ListItem> StateRows = StateTable.All.OrderBy(s => Array.IndexOf(StateTable.Groups, s.Group))
        .Select(s => new ListItem(s.Key, s.Label, s.Group, s.Hint, s.Find)).ToList();

    public static readonly IReadOnlyList<ListItem> WindowRows =
    [
        new(WindowTable.Any, WindowTable.Any, "Any", "Any window with a title bar, such as Inventory or Map."),
        .. WindowTable.All.OrderBy(w => Array.IndexOf(WindowTable.Groups, w.Group)).Select(w => new ListItem(w.Label, w.Label, w.Group, string.Empty, w.Find)),
    ];

    public static string ZoneName(uint id)
    {
        LoadZoneNames();
        return zoneNames!.GetValueOrDefault(id, string.Empty);
    }

    // The game has several copies of some zones under one name. The first one stands for all of them.
    public static ListItem? Zone(uint id) =>
        ZoneName(id) is { Length: > 0 } name ? new ListItem(zoneKeys!.GetValueOrDefault(name, id).ToString(), CardTable.Capital(name)) : null;

    // Towns, then each region, then the kinds of indoor zone. A town is in its region too.
    public static IReadOnlyList<ListItem> Zones() => zones ??= Read("Zone", () =>
    {
        LoadZoneNames();
        var rows = new List<ListItem>();
        var regions = new List<string>();
        foreach (var row in Plugin.DataManager.GetExcelSheet<TerritoryType>())
        {
            if (Zone(row.RowId) is not { } zone) continue;
            var use = row.TerritoryIntendedUse.RowId;
            var region = row.PlaceNameRegion.ValueNullable?.Name.ToString() ?? string.Empty;
            if (use == 0) rows.Add(zone with { Group = Towns });
            if (use <= 1 && region.Length > 0)
            {
                if (!regions.Contains(region)) regions.Add(region);
                rows.Add(zone with { Group = region });
            }
            else if (use > 1) rows.Add(zone with { Group = ZoneKind(World.PlacesOf(use)) });
        }
        // A quest's own copy of a zone is the same row, so it isn't listed again.
        var known = rows.Where(r => r.Group != OtherZones).Select(r => r.Key).ToHashSet();
        string[] order = [Towns, .. regions, .. ZoneKinds, OtherZones];
        return rows.Where(r => r.Group != OtherZones || !known.Contains(r.Key)).DistinctBy(r => (r.Group, r.Key))
            .OrderBy(r => Array.IndexOf(order, r.Group)).ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase).ToList();
    });

    public static IReadOnlyList<ListItem> Regions() => Zones().Select(z => z.Group).Distinct()
        .Where(g => g != Towns && g != OtherZones && !ZoneKinds.Contains(g)).Select(g => new ListItem(g, g)).ToList();

    public static IReadOnlyList<ListItem> Worlds() => worlds ??= Read("World", () => Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.World>()
        .Where(w => w.IsPublic && w.DataCenter.RowId > 0 && w.Name.ToString().Length > 0)
        .Select(w => new ListItem(w.Name.ToString(), w.Name.ToString(), w.DataCenter.ValueNullable?.Name.ToString() ?? string.Empty))
        .DistinctBy(w => w.Key).OrderBy(w => w.Group, StringComparer.OrdinalIgnoreCase).ThenBy(w => w.Label, StringComparer.OrdinalIgnoreCase).ToList());

    public static IReadOnlyList<ListItem> DataCenters() => Worlds().Select(w => w.Group).Distinct().Where(g => g.Length > 0).Select(g => new ListItem(g, g)).ToList();

    public static IReadOnlyList<ListItem> WeatherRows() => weatherRows ??= Plain(Weathers());

    public static IReadOnlyList<ListItem> StatusRows() => statusRows ??= Read("Online status", () =>
        Plain(Plugin.DataManager.GetExcelSheet<OnlineStatus>().Select(r => r.Name.ToString())));

    public static IReadOnlyList<ListItem> Effects() => effects ??= Read("Effect", () =>
        Plain(Plugin.DataManager.GetExcelSheet<Status>().Select(r => r.Name.ToString())));

    public static IReadOnlyList<ListItem> JobRows() => jobRows ??= Jobs().OrderBy(j => Array.IndexOf(RoleOrder, j.Role))
        .Select(j => new ListItem(j.Abbr, $"{j.Abbr}  {j.Name}", j.Role, string.Empty, j.Name)).ToList();

    public static List<ListItem> Plain(IEnumerable<string> names) => names.Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new ListItem(n, n)).ToList();

    private static string ZoneKind(HashSet<string> places) =>
        places.Contains("Housing") ? "Housing"
        : places.Contains("Inn") ? "Inns"
        : places.Contains("Dungeon") ? "Dungeons"
        : places.Contains("Trial") ? "Trials"
        : places.Contains("Raid") ? "Raids"
        : places.Contains("Alliance") ? "Alliance Raids"
        : places.Contains("DeepDungeon") ? "Deep Dungeons"
        : places.Contains("Field") ? "Field Operations"
        : places.Contains("GoldSaucer") ? "Gold Saucer"
        : places.Contains("PvP") ? "PvP" : OtherZones;

    private static void LoadZoneNames()
    {
        if (zoneNames is not null) return;
        var names = new Dictionary<uint, string>();
        var keys = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<TerritoryType>())
            {
                var name = row.PlaceName.ValueNullable?.Name.ToString() ?? string.Empty;
                if (name.Length == 0) continue;
                names[row.RowId] = name;
                keys.TryAdd(name, row.RowId);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Zone names failed");
        }
        zoneKeys = keys;
        zoneNames = names;
    }

    private static List<ListItem> Read(string what, Func<List<ListItem>> load)
    {
        try { return load(); }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "{What} list failed", what);
            return [];
        }
    }
}
