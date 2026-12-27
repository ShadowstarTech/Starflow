using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Starflow;

// A place for gear. Id is Glamourer's number for it, Saved its name in what Glamourer says you look like.
public sealed record GearPlace(string Key, string Name, string Saved, byte Id);

// What one place shows: the item, and its two dyes.
public readonly record struct Worn(ulong Item, byte Dye1, byte Dye2)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Item},{Dye1},{Dye2}");

    public static Worn? Read(string? text)
    {
        var parts = (text ?? string.Empty).Split(',');
        return parts.Length == 3 && ulong.TryParse(parts[0], out var item) && byte.TryParse(parts[1], out var one) && byte.TryParse(parts[2], out var two)
            ? new Worn(item, one, two) : null;
    }
}

// The Glamour Item and Show or Hide Gear cards. No Dalamud types, so it can be tested.
public static class Outfit
{
    // Each place is put back by itself, so cards for different places add up.
    public const string Slot = "look:";
    public const string Glasses = "glasses";
    public const string Item = "item", Dye = "dye", Real = "real", Nothing = "nothing";
    // A dye by its number, one of them all, or blank to leave it as it is.
    public const string AnyDye = "?";

    public static readonly GearPlace[] Places =
    [
        new("head", "Head", "Head", 3), new("body", "Body", "Body", 4), new("hands", "Hands", "Hands", 5), new("legs", "Legs", "Legs", 7),
        new("feet", "Feet", "Feet", 8), new("ears", "Earrings", "Ears", 9), new("neck", "Necklace", "Neck", 10), new("wrists", "Bracelets", "Wrists", 11),
        new("ring-right", "Right Ring", "RFinger", 12), new("ring-left", "Left Ring", "LFinger", 14), new(Glasses, "Glasses", "Glasses", 1),
        new("main", "Main Hand", "MainHand", 1), new("off", "Off Hand", "OffHand", 2),
    ];

    public static readonly string[] PlaceKeys = [.. Places.Select(p => p.Key)];
    public static readonly string[] PlaceNames = [.. Places.Select(p => p.Name)];
    public static readonly string[] Kinds = [Item, Dye, Real, Nothing];
    public static readonly string[] KindNames = ["Put On an Item", "Change Only the Dyes", "Show What I'm Really Wearing", "Show Nothing There"];

    // What can be shown or hidden: Glamourer's number for it, and where it says so.
    public static readonly (string Key, string Name, ulong Id, string Saved, string Field)[] Parts =
    [
        ("hat", "Headgear", 2, "Hat", "Show"), ("weapon", "Weapon", 8, "Weapon", "Show"), ("visor", "Visor", 4, "Visor", "IsToggled"), ("ears", "Viera Ears", 16, "VieraEars", "Show"),
    ];
    public static readonly string[] PartKeys = [.. Parts.Select(p => p.Key)];
    public static readonly string[] PartNames = [.. Parts.Select(p => p.Name)];

    public static GearPlace Place(Card card) => Array.Find(Places, p => Same(p.Key, card.Option)) ?? Places[0];

    public static string Kind(Card card) => Array.Find(Kinds, k => Same(k, card.Extra)) ?? Item;

    public static int Part(Card card) => Math.Max(0, Array.FindIndex(Parts, p => Same(p.Key, card.Option)));

    public static bool IsSlot(string key) => key.StartsWith(Slot, StringComparison.Ordinal);

    public static string? SlotOf(Card card) => card.Type switch
    {
        CardType.GlamourItem => Slot + Place(card).Key,
        CardType.GlamourShow => Slot + Parts[Part(card)].Key,
        _ => null,
    };

    public static string SlotName(string key)
    {
        var name = key[Slot.Length..];
        return Array.Find(Places, p => p.Key == name)?.Name.ToLowerInvariant() is { } place ? "your look: " + place
            : Array.Find(Parts, p => p.Key == name).Name is { } part ? "your look: " + part.ToLowerInvariant() : "your look";
    }

    // The item's number on a card: "=123", or 0.
    public static uint Number(string? value) => uint.TryParse((value ?? string.Empty).Trim().TrimStart('='), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

    public static (string One, string Two) Dyes(Card card)
    {
        var parts = (card.Detail ?? string.Empty).Split(',');
        return (Clean(parts[0]), parts.Length > 1 ? Clean(parts[1]) : string.Empty);
        static string Clean(string text) => text.Trim() is AnyDye ? AnyDye : byte.TryParse(text.Trim(), out var dye) ? dye.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    public static string PackDyes(string one, string two) => one.Length + two.Length == 0 ? string.Empty : $"{one},{two}";

    // What goes on. now is what shows there, real is what you have on underneath. Null when the card isn't filled in.
    public static Worn? Next(Card card, Worn now, Worn real, IReadOnlyList<byte> dyes, Func<int, int> roll)
    {
        var (one, two) = Dyes(card);
        var pair = (Pick(one, now.Dye1), Pick(two, now.Dye2));
        return Kind(card) switch
        {
            Real => real,
            // Nothing is 0 for Glamourer, whatever the place.
            Nothing => new Worn(0, 0, 0),
            Dye => one.Length + two.Length == 0 ? null : now with { Dye1 = pair.Item1, Dye2 = pair.Item2 },
            _ => Number(card.Value) is > 0 and var item ? new Worn(item, pair.Item1, pair.Item2) : null,
        };

        byte Pick(string dye, byte keep) => dye.Length == 0 ? keep : dye != AnyDye ? byte.Parse(dye, CultureInfo.InvariantCulture) : dyes.Count == 0 ? keep : dyes[roll(dyes.Count)];
    }

    // Glasses carry their number in the low end, under marks for what kind of number it is. A made-up one means none.
    public static ulong GlassesNumber(ulong saved) => saved >> 48 == 3 ? 0 : saved & 0xFFFF;

    public static string Chip(Card card)
    {
        if (card.Type == CardType.GlamourShow)
        {
            var part = Parts[Part(card)];
            return part.Key == "visor" ? $"Visor {(card.Flag ? "Down" : "Up")}" : $"{(card.Flag ? "Show" : "Hide")} {part.Name}";
        }
        var place = Place(card);
        var pool = RandomPick.Pool(card);
        return place.Name + ": " + Kind(card) switch
        {
            Real => "Your Own",
            Nothing => "Nothing",
            Dye => DyeNames(card) is { Length: > 0 } dyes ? dyes : "pick a dye",
            _ => SavedLists.NameOf(card) is { Length: > 0 } list ? list : pool.Count > 1 ? $"1 of {pool.Count}" : pool.Count == 1 && Number(pool[0]) > 0 ? Label(place.Key, pool[0]) : "pick an item",
        };
    }

    public static string Label(string place, string value)
    {
        var id = Number(value);
        return id == 0 ? value : place == Glasses ? Eval.GlassesName(id) is { Length: > 0 } pair ? pair : $"Glasses {id}" : Eval.ItemLabel(value);
    }

    public static string DyeNames(Card card)
    {
        var (one, two) = Dyes(card);
        return string.Join(" and ", new[] { one, two }.Where(d => d.Length > 0).Select(DyeName));
    }

    public static string DyeName(string dye) => dye.Length == 0 ? "As It Is" : dye == AnyDye ? "Random Dye" : dye == "0" ? "No Dye" : Eval.DyeName(byte.Parse(dye, CultureInfo.InvariantCulture)) is { Length: > 0 } name ? name : $"Dye {dye}";

    private static bool Same(string a, string? b) => a.Equals((b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
}
