using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Your saved gear sets, and which one a card means. No Dalamud types, so it can be tested.
public static class GearSets
{
    // What the engine keeps the old set under.
    public const string Slot = "gear-set";

    // Number is the one in the game's Gear Set List.
    public sealed record GearSet(int Number, string Name, string Job, int ItemLevel)
    {
        // "5. White Mage": how a card keeps it.
        public string Key => $"{Number}. {Name.Replace('|', ' ').Trim()}";
    }

    // Sets get moved around, so the name counts for more than the number. A number, a name, or a job works alone too.
    public static GearSet? Find(string? value, IReadOnlyList<GearSet> sets)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return null;
        if (sets.FirstOrDefault(s => Same(s.Key, text)) is { } exact) return exact;
        if (int.TryParse(text, out var number)) return sets.FirstOrDefault(s => s.Number == number);
        var dot = text.IndexOf(". ", StringComparison.Ordinal);
        var name = dot > 0 && int.TryParse(text[..dot], out _) ? text[(dot + 2)..].Trim() : text;
        return sets.FirstOrDefault(s => Same(s.Name.Replace('|', ' ').Trim(), name))
            ?? (name == text ? sets.Where(s => Same(s.Job, text)).MaxBy(s => s.ItemLevel) : null);
    }

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
}
