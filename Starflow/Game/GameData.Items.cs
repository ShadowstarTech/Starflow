using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Lumina.Excel.Sheets;

namespace Starflow;

// Items by name. There are about 45,000, so the whole list is read only once someone looks for an item they don't carry.
internal static partial class GameData
{
    private static Task<List<ListItem>>? items;
    private static List<ListItem> carried = [];
    private static long carriedAt;

    public static string ItemName(uint id)
    {
        try { return Plugin.DataManager.GetExcelSheet<Item>().GetRowOrDefault(id)?.Name.ToString() ?? string.Empty; }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Item name failed"); return string.Empty; }
    }

    // Null while it loads.
    public static IReadOnlyList<ListItem>? Items()
    {
        items ??= Task.Run(() => Plugin.DataManager.GetExcelSheet<Item>().Where(r => r.RowId > 1 && !r.Name.IsEmpty)
            .Select(r => new ListItem(r.RowId.ToString(CultureInfo.InvariantCulture), r.Name.ToString(), "All Items")).ToList());
        return items.IsCompletedSuccessfully ? items.Result : null;
    }

    // Your bags, crystals, and currencies. Gil has its own choice on the card.
    public static IReadOnlyList<ListItem> CarriedItems()
    {
        var now = Environment.TickCount64;
        if (carriedAt != 0 && now - carriedAt < 1500) return carried;
        carriedAt = now;
        carried = World.Carried().Where(i => i.Key != 1).Select(i => new ListItem(i.Key.ToString(CultureInfo.InvariantCulture), ItemName(i.Key), string.Empty, $"You have {i.Value}."))
            .Where(i => i.Label.Length > 0).OrderBy(i => i.Label, StringComparer.OrdinalIgnoreCase).ToList();
        return carried;
    }
}
