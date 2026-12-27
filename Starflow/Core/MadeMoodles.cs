using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Starflow;

// How a temporary Moodle looks. Icons has more than one for a random pick. Seconds 0 lasts until the flow stops.
public sealed record MoodleLook
{
    public List<int> Icons { get; init; } = [];
    public string Title { get; init; } = string.Empty;
    public string About { get; init; } = string.Empty;
    public int Type { get; init; }
    public int Stacks { get; init; } = 1;
    public int Seconds { get; init; }
    public string Effect { get; init; } = string.Empty;
    public bool ClickOff { get; init; }
}

// The Temporary Moodle card: the title in Value, the description in Option, and the rest in Extra.
// No Dalamud types, so it can be tested. Bridges.MadeMoodles hands it to the plugin.
public static class MadeMoodles
{
    public const string Slot = "moodle-made:";
    // Saved designs are lists of one, under this kind.
    public const string Kind = "moodle-design";
    // Older icons don't show in Moodles.
    public const int FirstIcon = 200_000;
    public const int StacksMax = 16;
    public const int LongestDays = 30;
    // In a list of random titles, a description of its own can follow each.
    public const string Split = "::";
    public static readonly string[] Types = ["Positive", "Negative", "Special"];

    public static string SlotOf(Card card) => Slot + card.Id;

    // One id for each card, so putting it on again changes the one that is there and none of yours.
    public static Guid IdOf(string slot) => Guid.TryParse(slot[Slot.Length..], out var id) ? id : Guid.Empty;

    public static MoodleLook Read(Card card)
    {
        var bits = (card.Extra ?? string.Empty).Split(';').Select(b => b.Split('=', 2)).Where(b => b.Length == 2).GroupBy(b => b[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        int Number(string key, int usual, int low, int high) => bits.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, low, high) : usual;
        var parts = (card.Value ?? string.Empty).Split(Split, 2);
        return new MoodleLook
        {
            Icons = bits.GetValueOrDefault("icon", string.Empty).Split(',').Select(i => int.TryParse(i, out var n) ? n : 0).Where(i => i >= FirstIcon).Distinct().ToList(),
            Title = parts[0].Trim(),
            About = parts.Length > 1 ? parts[1].Trim() : card.Option ?? string.Empty,
            Type = Number("type", 0, 0, 2),
            Stacks = Number("stacks", 1, 1, StacksMax),
            Seconds = Number("for", 0, 0, LongestDays * 86400),
            Effect = bits.GetValueOrDefault("effect", string.Empty),
            ClickOff = bits.ContainsKey("off"),
        };
    }

    public static string Pack(MoodleLook look)
    {
        var bits = new List<string>();
        if (look.Icons.Count > 0) bits.Add("icon=" + string.Join(',', look.Icons));
        if (look.Type != 0) bits.Add($"type={look.Type}");
        if (look.Stacks > 1) bits.Add($"stacks={look.Stacks}");
        if (look.Seconds > 0) bits.Add($"for={look.Seconds}");
        if (look.Effect.Length > 0) bits.Add("effect=" + look.Effect.Replace(";", string.Empty));
        if (look.ClickOff) bits.Add("off=1");
        return string.Join(';', bits);
    }

    public static void Put(Card card, MoodleLook look)
    {
        RandomPick.Off(card);
        (card.Value, card.Option, card.Extra) = (look.Title, look.About, Pack(look));
    }

    public static string? Gap(Card card)
    {
        var look = Read(card);
        return look.Icons.Count == 0 ? "icon" : look.Title.Length == 0 ? "title" : null;
    }

    // The words filled in, on one icon.
    public static MoodleLook Filled(Card card, World world, Func<int, int> roll)
    {
        var look = Read(card);
        return look with
        {
            Icons = look.Icons.Count > 1 ? [look.Icons[roll(look.Icons.Count)]] : look.Icons,
            Title = Tokens.Fill(look.Title, world).Trim(),
            About = Tokens.Fill(look.About, world).Trim(),
        };
    }

    // For a saved design.
    public static string Save(Card card) => JsonSerializer.Serialize(Read(card));

    public static MoodleLook? Load(string? text)
    {
        try { return JsonSerializer.Deserialize<MoodleLook>(text ?? string.Empty); }
        catch (JsonException) { return null; }
    }

    // The way Moodles' own Import button takes one.
    public static string ForMoodles(MoodleLook look, Guid id)
    {
        var time = TimeSpan.FromSeconds(look.Seconds);
        return new JsonObject
        {
            ["GUID"] = id.ToString(), ["IconID"] = look.Icons.FirstOrDefault(), ["Title"] = look.Title, ["Description"] = look.About, ["CustomFXPath"] = look.Effect,
            ["Type"] = look.Type, ["Modifiers"] = look.ClickOff ? 1 : 0, ["Stacks"] = look.Stacks, ["NoExpire"] = look.Seconds == 0,
            ["Days"] = time.Days, ["Hours"] = time.Hours, ["Minutes"] = time.Minutes, ["Seconds"] = time.Seconds,
        }.ToJsonString();
    }
}

// One Moodle on you. Ends is when its time is up, as far as Starflow saw it start.
public sealed record MoodleOnYou(string Id, string Title, int Stacks, DateTime? Ends);

// What changed between two looks at the Moodles on you. No Dalamud types, so it can be tested.
public sealed class MoodleChanges
{
    public const string On = "on", Off = "off", Ended = "ended", Stacks = "stacks";
    public static readonly string[] Keys = ["any", On, Off, Ended, Stacks];
    public static readonly string[] Names = ["Any of These", "It Went On", "It Came Off", "Its Time Ran Out", "Its Stacks Changed"];

    private Dictionary<string, MoodleOnYou>? before;

    // The next look starts over, so a login or a pause is not a change.
    public void Rest() => before = null;

    public List<(string What, string Title)> See(IReadOnlyList<(string Id, string Title, int Stacks, double Lasts)> on, DateTime now)
    {
        var changes = new List<(string, string)>();
        var next = new Dictionary<string, MoodleOnYou>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, title, stacks, lasts) in on)
        {
            var known = before?.GetValueOrDefault(id);
            next[id] = new MoodleOnYou(id, title, stacks, known?.Ends ?? (lasts > 0 ? now.AddSeconds(lasts) : null));
            if (before is null) continue;
            if (known is null) changes.Add((On, title));
            else if (known.Stacks != stacks) changes.Add((Stacks, title));
        }
        foreach (var gone in before?.Values.Where(m => !next.ContainsKey(m.Id)) ?? [])
            changes.Add((gone.Ends is { } end && now >= end.AddSeconds(-2) ? Ended : Off, gone.Title));
        before = next;
        return changes;
    }
}
