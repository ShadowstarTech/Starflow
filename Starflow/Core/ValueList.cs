using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One row to tick in a card's list. Alone rows stand for all or none, so they clear the others.
// Word rows are the card's own words, such as "dungeon", next to rows that are names.
public sealed record ListItem(string Key, string Label, string Group = "", string Hint = "", string Find = "", bool Alone = false, bool Word = false);

// A card value that holds many: "a | b | c". "=" in front means exactly that one, picked from a list.
// Without it, typed text matches part of a name. No Dalamud types, so it can be tested.
public static class ValueList
{
    private static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

    // A /regex/ is one value, whatever is inside it.
    public static List<string> Parts(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return [];
        if (Match.IsRegex(text, out _)) return [text];
        return text.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(Same).ToList();
    }

    public static string Token(ListItem item, bool exact) => exact && !item.Alone && !item.Word ? "=" + item.Key : item.Key;

    // The same as comparing with its token, without making one. The long lists ask this for every row.
    public static bool Is(ListItem item, string part, bool exact) => exact && !item.Alone && !item.Word
        ? part.StartsWith('=') && part.AsSpan(1).Equals(item.Key, StringComparison.OrdinalIgnoreCase) : part.Equals(item.Key, StringComparison.OrdinalIgnoreCase);

    public static string Add(string? value, IEnumerable<ListItem> add, bool exact, IReadOnlyList<ListItem> all) =>
        string.Join('|', Add(Match.IsRegex(value ?? string.Empty, out _) ? [] : Parts(value), add, exact, all));

    public static List<string> Add(List<string> have, IEnumerable<ListItem> add, bool exact, IReadOnlyList<ListItem> all)
    {
        var parts = have.ToList();
        foreach (var item in add)
        {
            if (item.Alone) parts.Clear();
            else parts.RemoveAll(p => all.Any(a => a.Alone && Same.Equals(a.Key, p)));
            var token = Token(item, exact);
            if (!parts.Contains(token, Same)) parts.Add(token);
        }
        return parts;
    }

    public static string Remove(string? value, IEnumerable<string> tokens) => string.Join('|', Remove(Parts(value), tokens));

    public static List<string> Remove(List<string> have, IEnumerable<string> tokens)
    {
        var gone = tokens.ToHashSet(Same);
        return have.FindAll(p => !gone.Contains(p));
    }

    // Names you type yourself, with commas or lines between them. One that is on the list counts as picked from it.
    // whole: the card compares whole names, so a typed one is as good as a picked one.
    public static List<string> Own(List<string> have, string? text, IReadOnlyList<ListItem> items, bool exact, bool whole)
    {
        var parts = have.FindAll(p => !items.Any(a => a.Alone && Same.Equals(a.Key, p)));
        foreach (var bit in (text ?? string.Empty).Split([',', '|', ';', '\n', '\r', '\t'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var name = bit.TrimStart('=').Trim();
            if (name.Length == 0) continue;
            var row = items.FirstOrDefault(i => Same.Equals(i.Label, name) || Same.Equals(i.Key, name));
            var token = row is not null ? Token(row, exact) : exact && whole ? "=" + name : name;
            if (whole && parts.Contains(name, Same)) continue;
            if (!parts.Contains(token, Same)) parts.Add(token);
        }
        return parts;
    }

    // For the card: up to three written out, else how many.
    public static string Say(string? value, bool all = false, Func<string, string>? name = null)
    {
        var parts = Parts(value);
        var names = parts.ConvertAll(p => Name(p, name));
        if (names.Count == 1) return names[0];
        var text = string.Join(all ? " and " : ", ", names);
        return names.Count <= 3 && text.Length <= 50 ? text : $"{(all ? "All" : "Any")} of {names.Count}";
    }

    public static string Name(string part, Func<string, string>? name = null) =>
        part == "=" ? "Nothing" : name is not null ? name(part) : part.StartsWith('=') ? part[1..].Trim() : part;

    // Every word has to be somewhere in the row.
    public static List<ListItem> Search(IReadOnlyList<ListItem> items, string? text)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var seen = new HashSet<string>(Same);
        return items.Where(i => words.All(w => i.Label.Contains(w, StringComparison.OrdinalIgnoreCase)
                || i.Find.Contains(w, StringComparison.OrdinalIgnoreCase) || i.Group.Contains(w, StringComparison.OrdinalIgnoreCase)
                || Same.Equals(i.Key, w.TrimStart('#'))) && seen.Add(i.Key))
            .OrderBy(i => words.Length > 0 && i.Label.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToList();
    }

    // A pasted list: lines, or commas, bars, semicolons, or tabs between them. Names that fit no row come back, so nothing is dropped quietly.
    public static (List<ListItem> Found, List<string> Missing) Paste(string? text, IReadOnlyList<ListItem> items)
    {
        var found = new List<ListItem>();
        var missing = new List<string>();
        foreach (var line in (text ?? string.Empty).Split(['\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            // A name with a comma in it is tried whole first.
            if (Find(line, items) is { } whole) { found.Add(whole); continue; }
            foreach (var bit in line.Split([',', '|', ';', '\t'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (Find(bit, items) is { } item) found.Add(item);
                else if (!missing.Contains(bit, Same)) missing.Add(bit);
            }
        }
        return (found.DistinctBy(i => i.Key, Same).ToList(), missing);
    }

    private static ListItem? Find(string text, IReadOnlyList<ListItem> items)
    {
        var name = text.Trim().Trim('"', '*', '-', '•').Trim();
        if (name.Length == 0) return null;
        var key = name.TrimStart('#', '=').Trim();
        if (items.FirstOrDefault(i => Same.Equals(i.Label, name) || Same.Equals(i.Key, key)) is { } exact) return exact;
        // Part of a name is enough when only one row has it.
        if (name.Length < 4) return null;
        var close = items.Where(i => i.Label.Contains(name, StringComparison.OrdinalIgnoreCase)).DistinctBy(i => i.Key, Same).Take(2).ToList();
        return close.Count == 1 ? close[0] : null;
    }
}
