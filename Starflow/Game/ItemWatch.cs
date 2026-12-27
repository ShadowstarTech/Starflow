using System;
using System.Collections.Generic;
using Dalamud.Game.Inventory;
using Dalamud.Game.Inventory.InventoryEventArgTypes;

namespace Starflow;

// Notices what goes into your bags, but only while a card or an open window wants to know.
internal static class ItemWatch
{
    private static bool on;
    private static DateTime from;

    public static void Listen(bool want)
    {
        if (want == on) return;
        on = want;
        from = DateTime.UtcNow.AddSeconds(3);
        if (want) Plugin.GameInventory.InventoryChanged += OnChanged;
        else Plugin.GameInventory.InventoryChanged -= OnChanged;
    }

    private static bool Counts(GameInventoryType type) => type is GameInventoryType.Inventory1 or GameInventoryType.Inventory2 or GameInventoryType.Inventory3 or GameInventoryType.Inventory4
        or GameInventoryType.Crystals or GameInventoryType.Currency or GameInventoryType.KeyItems;

    private static void OnChanged(IReadOnlyCollection<InventoryEventArgs> events)
    {
        var now = DateTime.UtcNow;
        // Your bags fill up as you log in or arrive. That isn't getting anything.
        if (now < from || GameWatch.Moments.LoggedOut || (GameWatch.Moments.LastArrival is { } arrived && now - arrived < TimeSpan.FromSeconds(3))) return;
        var net = new Dictionary<uint, int>();
        foreach (var change in events)
        {
            if (!Counts(change.Item.ContainerType)) continue;
            switch (change)
            {
                case InventoryItemAddedArgs added: Add(added.Item.BaseItemId, added.Item.Quantity); break;
                case InventoryItemRemovedArgs removed: Add(removed.Item.BaseItemId, -removed.Item.Quantity); break;
                case InventoryItemChangedArgs changed when changed.OldItemState.BaseItemId == changed.Item.BaseItemId:
                    Add(changed.Item.BaseItemId, changed.Item.Quantity - changed.OldItemState.Quantity);
                    break;
                case InventoryItemChangedArgs swapped:
                    Add(swapped.OldItemState.BaseItemId, -swapped.OldItemState.Quantity);
                    Add(swapped.Item.BaseItemId, swapped.Item.Quantity);
                    break;
            }
        }
        foreach (var (id, count) in net)
        {
            if (count > 0 && GameData.ItemName(id) is { Length: > 0 } name)
                GameWatch.Moments.Add(Moments.Item, id.ToString(System.Globalization.CultureInfo.InvariantCulture), name, now, count);
        }

        void Add(uint id, int count) => net[id] = net.GetValueOrDefault(id) + count;
    }
}
