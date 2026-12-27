using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace Starflow;

// Group is the family of colors the game sorts it under.
internal sealed record DyeRow(string Key, string Name, Vector3 Color, int Shade);

// Gear by where it goes, dyes, and glasses.
internal static partial class GameData
{
    private static Task<Dictionary<string, List<ListItem>>>? gear;
    private static List<DyeRow>? dyes;
    private static byte[]? dyeNumbers;
    private static List<ListItem>? glasses;

    // Everything that goes in one place. Null while it loads.
    public static IReadOnlyList<ListItem>? GearFor(string place)
    {
        if (place == Outfit.Glasses) return GlassesRows;
        gear ??= Task.Run(ReadGear);
        return gear.IsCompletedSuccessfully ? gear.Result.GetValueOrDefault(place) ?? [] : null;
    }

    private static Dictionary<string, List<ListItem>> ReadGear()
    {
        var all = Outfit.PlaceKeys.ToDictionary(k => k, _ => new List<ListItem>());
        foreach (var item in Plugin.DataManager.GetExcelSheet<Item>())
        {
            if (item.EquipSlotCategory.RowId == 0 || item.Name.IsEmpty || item.EquipSlotCategory.ValueNullable is not { } fits) continue;
            var row = new ListItem(item.RowId.ToString(CultureInfo.InvariantCulture), item.Name.ToString(), item.ItemUICategory.ValueNullable?.Name.ToString() ?? string.Empty);
            foreach (var place in PlacesOf(fits)) all[place].Add(row);
        }
        return all;
    }

    private static IEnumerable<string> PlacesOf(EquipSlotCategory fits)
    {
        if (fits.MainHand > 0) yield return "main";
        if (fits.OffHand > 0) yield return "off";
        if (fits.Head > 0) yield return "head";
        if (fits.Body > 0) yield return "body";
        if (fits.Gloves > 0) yield return "hands";
        if (fits.Legs > 0) yield return "legs";
        if (fits.Feet > 0) yield return "feet";
        if (fits.Ears > 0) yield return "ears";
        if (fits.Neck > 0) yield return "neck";
        if (fits.Wrists > 0) yield return "wrists";
        if (fits.FingerR > 0) yield return "ring-right";
        if (fits.FingerL > 0) yield return "ring-left";
    }

    // What you carry that goes there.
    public static IReadOnlyList<ListItem> CarriedGear(string place)
    {
        if (place == Outfit.Glasses) return GlassesRows;
        var sheet = Plugin.DataManager.GetExcelSheet<Item>();
        return CarriedItems().Where(i => sheet.GetRowOrDefault(uint.Parse(i.Key, CultureInfo.InvariantCulture))?.EquipSlotCategory.ValueNullable is { } fits && PlacesOf(fits).Contains(place)).ToList();
    }

    public static IReadOnlyList<ListItem> GlassesRows => glasses ??= Plugin.DataManager.GetExcelSheet<Glasses>().Where(g => g.RowId > 0 && !g.Name.IsEmpty)
        .Select(g => new ListItem(g.RowId.ToString(CultureInfo.InvariantCulture), g.Name.ToString())).OrderBy(g => g.Label, StringComparer.OrdinalIgnoreCase).ToList();

    public static string GlassesName(uint id) => GlassesRows.FirstOrDefault(g => g.Key == id.ToString(CultureInfo.InvariantCulture))?.Label ?? string.Empty;

    public static IReadOnlyList<DyeRow> Dyes => dyes ??= Plugin.DataManager.GetExcelSheet<Stain>().Where(s => s.RowId is > 0 and < 256 && !s.Name.IsEmpty)
        .OrderBy(s => s.Shade).ThenBy(s => s.SubOrder).Select(s => new DyeRow(s.RowId.ToString(CultureInfo.InvariantCulture), s.Name.ToString(),
            new Vector3(s.Color >> 16 & 255, s.Color >> 8 & 255, s.Color & 255) / 255f, s.Shade)).ToList();

    public static IReadOnlyList<byte> DyeNumbers => dyeNumbers ??= [.. Dyes.Select(d => byte.Parse(d.Key, CultureInfo.InvariantCulture))];

    public static string DyeName(byte id) => Dyes.FirstOrDefault(d => d.Key == id.ToString(CultureInfo.InvariantCulture))?.Name ?? string.Empty;

    // What you really have on there, with the glamour on the piece itself, as others see it without Glamourer.
    public static unsafe Worn? WornAt(string place)
    {
        if (place == Outfit.Glasses) return new Worn(Plugin.ObjectTable.LocalPlayer is { } me ? ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)me.Address)->DrawData.GlassesIds[0] : 0u, 0, 0);
        var manager = InventoryManager.Instance();
        var on = manager is null ? null : manager->GetInventoryContainer(InventoryType.EquippedItems);
        var at = Array.IndexOf(EquippedOrder, place);
        if (on is null || !on->IsLoaded || at < 0) return null;
        var item = on->GetInventorySlot(at);
        if (item is null || item->ItemId == 0) return new Worn(0, 0, 0);
        return new Worn(item->GlamourId != 0 ? item->GlamourId : item->ItemId, item->Stains[0], item->Stains[1]);
    }

    // The game's own order. The sixth was the belt.
    private static readonly string[] EquippedOrder = ["main", "off", "head", "body", "hands", "belt", "legs", "feet", "ears", "neck", "wrists", "ring-right", "ring-left"];
}
