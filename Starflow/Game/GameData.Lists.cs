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
    private static List<ListItem>? duties;
    private static List<ListItem>? emoteRows;
    private static Dictionary<uint, string>? dutyNames;
    private static List<ListItem>? areas;
    private static List<ListItem>? holes;
    private static List<ListItem>? furnishings;
    private static Dictionary<uint, string>? furnitureNames;

    // The game's own kinds of duty, in the order they are listed. Kinds without a name here go last.
    private static readonly uint[] DutyOrder = [2, 4, 5, AllianceRaids, 37, 28, 30, 21, 26, 29, 38, 6, 3, 9, 16, 19, 27, 7];
    private const uint AllianceRaids = 1000;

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

    public static string DutyName(uint id)
    {
        if (dutyNames is null) Duties();
        return dutyNames?.GetValueOrDefault(id, string.Empty) ?? string.Empty;
    }

    // Every duty a zone leads to, by kind and level. Some duties have no zone of their own, so there is no telling when you are in them.
    public static IReadOnlyList<ListItem> Duties() => duties ??= Read("Duty", () =>
    {
        var rows = new List<(uint Kind, int Level, ListItem Item)>();
        var names = new Dictionary<uint, string>();
        foreach (var zone in Plugin.DataManager.GetExcelSheet<TerritoryType>())
        {
            if (zone.ContentFinderCondition.ValueNullable is not { RowId: > 0 } duty) continue;
            var name = duty.Name.ToString();
            if (name.Length == 0 || !names.TryAdd(duty.RowId, name)) continue;
            var alliance = duty.ContentType.RowId == 5 && World.PlacesOf(zone.TerritoryIntendedUse.RowId).Contains("Alliance");
            var group = alliance ? "Alliance Raids" : duty.ContentType.ValueNullable?.Name.ToString() ?? string.Empty;
            rows.Add((alliance ? AllianceRaids : duty.ContentType.RowId, duty.ClassJobLevelRequired,
                new ListItem(duty.RowId.ToString(), CardTable.Capital(name), group.Length > 0 ? group : OtherZones, duty.ClassJobLevelRequired > 1 ? $"Level {duty.ClassJobLevelRequired}." : string.Empty)));
        }
        dutyNames = names;
        // The game has two copies of a few. One row stands for both, since they share a name.
        return rows.OrderBy(r => r.Item.Group == OtherZones ? int.MaxValue : Array.IndexOf(DutyOrder, r.Kind) is >= 0 and var at ? at : DutyOrder.Length)
            .ThenBy(r => r.Level).ThenBy(r => r.Item.Label, StringComparer.OrdinalIgnoreCase)
            .Select(r => r.Item).DistinctBy(i => (i.Group, i.Label)).ToList();
    });

    // The card's own words first, then every duty by name.
    public static IReadOnlyList<ListItem> DutyRows() => dutyRows ??= [.. Catalog.DutyKinds, .. Duties()];

    private static List<ListItem>? dutyRows;

    // Not kept until there is something to keep.
    public static IReadOnlyList<ListItem> EmoteRows()
    {
        if (emoteRows is { Count: > 0 }) return emoteRows;
        return emoteRows = Plain(EmoteWatch.Names());
    }

    // Every ability players have, by job. The ones without a job, such as role actions and duty actions, come last.
    public static IReadOnlyList<ListItem> AbilityRows() => abilityRows ??= Read("Ability", () =>
    {
        // Sprint, Teleport, and Return are everyone's, and the game doesn't mark them.
        uint[] shared = [3, 5, 6];
        const string everyone = "Role, Duty, and Shared";
        var names = Jobs().Select((j, i) => (j, i)).ToDictionary(p => p.j.Abbr, p => (p.j.Name, p.i), StringComparer.OrdinalIgnoreCase);
        return Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>()
            .Where(a => (a.IsPlayerAction && !a.IsPvP) || shared.Contains(a.RowId))
            .Select(a =>
            {
                // "CNJ WHM" is White Mage. A longer list is a role action.
                var jobs = (a.ClassJobCategory.ValueNullable?.Name.ToString() ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var job = jobs.Length is 1 or 2 && names.TryGetValue(jobs[^1], out var found) ? found : (Name: everyone, i: int.MaxValue);
                return (Name: a.Name.ToString(), Group: job.Name, Order: job.i);
            })
            .Where(a => a.Name.Length > 0).OrderBy(a => a.Order).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(a => new ListItem(a.Name, a.Name, a.Group)).ToList();
    });

    private static IReadOnlyList<ListItem>? abilityRows;
    private static readonly Dictionary<uint, string> abilityNames = [];

    public static string AbilityName(uint id) => abilityNames.TryGetValue(id, out var name) ? name : abilityNames[id] = AbilityWatch.NameOf(id);

    public static IReadOnlyList<ListItem> WeatherRows() => weatherRows ??= Plain(Weathers());

    public static IReadOnlyList<ListItem> StatusRows() => statusRows ??= Read("Online status", () =>
        Plain(Plugin.DataManager.GetExcelSheet<OnlineStatus>().Select(r => r.Name.ToString())));

    public static IReadOnlyList<ListItem> Effects() => effects ??= Read("Effect", () =>
        Plain(Plugin.DataManager.GetExcelSheet<Status>().Select(r => r.Name.ToString())));

    public static IReadOnlyList<ListItem> JobRows() => jobRows ??= Jobs().OrderBy(j => Array.IndexOf(RoleOrder, j.Role))
        .Select(j => new ListItem(j.Abbr, $"{j.Abbr}  {j.Name}", j.Role, string.Empty, j.Name)).ToList();

    // The places written on each zone's map. Zone exits are left out: they are named after the zone next door.
    public static IReadOnlyList<ListItem> Areas() => areas ??= Read("Area", () =>
    {
        const byte plain = 0, aetheryte = 3;
        var rows = new List<ListItem>();
        var markers = Plugin.DataManager.GetSubrowExcelSheet<MapMarker>();
        foreach (var zone in Plugin.DataManager.GetExcelSheet<TerritoryType>())
        {
            if (zone.Map.ValueNullable is not { } map || ZoneName(zone.RowId) is not { Length: > 0 } zoneName || markers.GetRowOrDefault(map.MapMarkerRange) is not { } marks) continue;
            foreach (var mark in marks)
            {
                if (mark.DataType is not (plain or aetheryte)) continue;
                // A guild's name is on a second line, and isn't part of the area's.
                var name = (mark.PlaceNameSubtext.ValueNullable?.Name.ToString() ?? string.Empty).Split('\n')[0].Trim();
                if (name.Length > 1) rows.Add(new ListItem(name, name, CardTable.Capital(zoneName)));
            }
        }
        return Grouped(rows);
    });

    public static IReadOnlyList<ListItem> Holes() => holes ??= Read("Fishing hole", () => Grouped(Plugin.DataManager.GetExcelSheet<FishingSpot>()
        .Where(s => s.TerritoryType.RowId > 0 && (s.X != 0 || s.Z != 0))
        .Select(s => (Name: s.PlaceName.ValueNullable?.Name.ToString() ?? string.Empty, Zone: CardTable.Capital(ZoneName(s.TerritoryType.RowId))))
        .Where(s => s.Name.Length > 0).Select(s => new ListItem(s.Name, s.Name, s.Zone))));

    public static IReadOnlyList<ListItem> Furnishings()
    {
        LoadFurniture();
        return furnishings!;
    }

    // What a placed furnishing or garden bed is called. The game numbers the two apart, and sometimes leaves that part off.
    public static string FurnitureName(uint id, bool indoors)
    {
        LoadFurniture();
        return furnitureNames!.GetValueOrDefault(id) ?? furnitureNames!.GetValueOrDefault((id & 0xFFFF) | (indoors ? 0x30000u : 0x20000u)) ?? string.Empty;
    }

    private static void LoadFurniture()
    {
        if (furnishings is not null) return;
        var names = new Dictionary<uint, string>();
        var rows = Read("Furniture", () =>
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<HousingYardObject>()) Add(row.RowId, row.Item.ValueNullable?.Name.ToString());
            foreach (var row in Plugin.DataManager.GetExcelSheet<HousingFurniture>()) Add(row.RowId, row.Item.ValueNullable?.Name.ToString());
            return Grouped(names.Select(n => new ListItem(n.Value, n.Value, n.Key < 0x30000 ? "Garden and Yard" : "Indoor Furnishings")));
        });
        furnitureNames = names;
        furnishings = rows;

        void Add(uint id, string? name)
        {
            if (!string.IsNullOrEmpty(name)) names[id] = name;
        }
    }

    // Reads the long lists ahead of time, off the game's own thread, so the first card you open doesn't wait for them.
    public static void Warm() => System.Threading.Tasks.Task.Run(() =>
    {
        Zones();
        Duties();
        Effects();
        Areas();
        Holes();
        Furnishings();
        Worlds();
        WeatherRows();
        StatusRows();
        JobRows();
    });

    private static List<ListItem> Grouped(IEnumerable<ListItem> rows) => rows.DistinctBy(r => (r.Group, r.Key))
        .OrderBy(r => r.Group, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase).ToList();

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
