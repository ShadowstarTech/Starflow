using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Your bags and what you wear, as far as a card asks. No Dalamud types, so it can be tested.
public sealed class Belongings
{
    public int FreeSlots { get; init; }
    public int Gil { get; init; }
    // How many you carry of an item, by its number. High quality counts too.
    public Func<uint, int> Count { get; init; } = _ => 0;
    // The most worn piece, in percent, and what it is. 100 with nothing on.
    public int LowestDurability { get; init; } = 100;
    public string MostWorn { get; init; } = string.Empty;
    // Pieces at full spiritbond.
    public int Bonded { get; init; }

    public const string Free = "free";
    public const string Item = "item";
    public const string Money = "gil";
    public static readonly string[] BagKeys = [Free, Item, Money];
    public static readonly string[] BagNames = ["Free Bag Slots", "How Many of an Item", "Gil"];

    public const string Durability = "durability";
    public const string Bond = "bond";
    public static readonly string[] GearKeys = [Durability, Bond];
    public static readonly string[] GearNames = ["Lowest Durability", "Pieces at Full Spiritbond"];

    public static string Pick(string? option, string[] keys) => option is not null && keys.Contains(option) ? option : keys[0];

    // The rule each one starts with.
    public static string Usual(string kind) => kind switch { Item => "<=5", Money => ">=1000000", Durability => "<=30", Bond => ">=1", _ => "<=5" };

    public static List<uint> Items(Card card) =>
        [.. ValueList.Parts(card.Extra).Select(p => uint.TryParse(p.TrimStart('='), out var id) ? id : 0).Where(id => id > 0)];

    public bool Bags(Card card, string rule)
    {
        switch (Pick(card.Option, BagKeys))
        {
            case Money: return Match.Number(Gil, rule);
            case Item:
                var items = Items(card);
                return items.Count > 0 && (card.All ? items.All(Fits) : items.Any(Fits));
            default: return Match.Number(FreeSlots, rule);
        }

        bool Fits(uint id) => Match.Number(Count(id), rule);
    }

    public bool Gear(Card card, string rule) => Match.Number(Pick(card.Option, GearKeys) == Bond ? Bonded : LowestDurability, rule);
}
