using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace Starflow;

// Your bags, your gear, and the weather to come. Read only when something asks.
public sealed partial class World
{
    private static readonly InventoryType[] BagTypes = [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4];
    private static readonly InventoryType[] CarriedTypes = [.. BagTypes, InventoryType.Currency, InventoryType.Crystals];

    // Weapon to rings. The soul crystal comes after them, and it neither wears down nor bonds.
    private const int GearSlots = 13;

    private static unsafe Belongings? ReadBelongings()
    {
        var manager = InventoryManager.Instance();
        if (manager is null) return null;
        var bag = manager->GetInventoryContainer(InventoryType.Inventory1);
        var worn = manager->GetInventoryContainer(InventoryType.EquippedItems);
        if (bag is null || !bag->IsLoaded || worn is null || !worn->IsLoaded) return null;

        // The game keeps durability as 0 to 30000, and spiritbond as 0 to 10000.
        var (lowest, bonded, most) = (30000, 0, 0u);
        for (var i = 0; i < Math.Min(worn->Size, GearSlots); i++)
        {
            var item = worn->GetInventorySlot(i);
            if (item is null || item->ItemId == 0) continue;
            if (item->Condition < lowest) (lowest, most) = (item->Condition, item->ItemId);
            if (item->SpiritbondOrCollectability >= 10000) bonded++;
        }
        return new Belongings
        {
            FreeSlots = (int)manager->GetEmptySlotsInBag(),
            Gil = (int)manager->GetGil(),
            Count = CountItem,
            LowestDurability = (int)Math.Ceiling(lowest / 300.0),
            MostWorn = most == 0 ? string.Empty : GameData.ItemName(most),
            Bonded = bonded,
        };
    }

    private static unsafe int CountItem(uint id)
    {
        var manager = InventoryManager.Instance();
        return manager is null ? 0 : manager->GetInventoryItemCount(id) + manager->GetInventoryItemCount(id, true);
    }

    // What you carry, for the item picker.
    internal static unsafe Dictionary<uint, int> Carried()
    {
        var found = new Dictionary<uint, int>();
        var manager = InventoryManager.Instance();
        if (manager is null) return found;
        foreach (var type in CarriedTypes)
        {
            var bag = manager->GetInventoryContainer(type);
            if (bag is null || !bag->IsLoaded) continue;
            for (var i = 0; i < bag->Size; i++)
            {
                var item = bag->GetInventorySlot(i);
                if (item is not null && item->ItemId != 0) found[item->ItemId] = found.GetValueOrDefault(item->ItemId) + item->Quantity;
            }
        }
        return found;
    }

    // Names of the effects on someone, and the seconds left on those that run out.
    private static (List<string> Names, Dictionary<string, double> Left) EffectsOf(Dalamud.Game.ClientState.Statuses.StatusList? list)
    {
        var names = new List<string>();
        var left = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (list is null) return (names, left);
        foreach (var status in list)
        {
            if (status is null || status.StatusId == 0) continue;
            var name = status.GameData.ValueNullable?.Name.ToString() ?? string.Empty;
            if (name.Length == 0) continue;
            names.Add(name);
            // A minus is an effect the game hasn't confirmed yet. 0 is one that stays.
            var seconds = Math.Abs((double)status.RemainingTime);
            if (seconds > 0 && (!left.TryGetValue(name, out var other) || seconds < other)) left[name] = seconds;
        }
        return (names, left);
    }

    private const int WindowsAhead = 8;

    private static List<(string Weather, int Minutes)> ReadAhead(TerritoryType? territory)
    {
        var list = new List<(string, int)>();
        if (territory?.WeatherRate.ValueNullable is not { } rate) return list;
        var rates = new byte[rate.Rate.Count];
        for (var i = 0; i < rates.Length; i++) rates[i] = rate.Rate[i];
        var unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var start = Forecast.WindowStart(unix);
        for (var i = 1; i <= WindowsAhead; i++)
        {
            var at = start + i * Forecast.WindowSeconds;
            var slot = Forecast.Pick(Forecast.Chance(at), rates);
            var name = slot < 0 || slot >= rate.Weather.Count ? string.Empty : rate.Weather[slot].ValueNullable?.Name.ToString() ?? string.Empty;
            if (name.Length > 0) list.Add((name, (int)Math.Ceiling((at - unix) / 60.0)));
        }
        return list;
    }
}
