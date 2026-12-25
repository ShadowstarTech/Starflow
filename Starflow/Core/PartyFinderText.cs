using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Starflow;

// What the Party Finder Text card fills in on the recruitment form: the comment, and the choices you kept with it.
// The duty and the password are left alone. No Dalamud types, so it can be tested.
public static class PartyFinderText
{
    // The game keeps the comment in 192 bytes, with one for the end. Some letters take more than one.
    public const int BytesMax = 191;

    public static readonly string[] Objectives = ["No Objective", "Duty Completion", "Practice", "Loot"];
    public static readonly string[] Languages = ["Japanese", "English", "German", "French"];

    // Objective is a place in Objectives. Speaks has one bit for each of Languages.
    public sealed record Setup(int Objective, bool Beginners, int Speaks, bool WorldOnly, bool OnePerJob);

    // One line, without the parts only the game can write, cut to what fits.
    public static string Fit(string? text)
    {
        var clean = new StringBuilder();
        var size = 0;
        foreach (var rune in (text ?? string.Empty).Replace('\n', ' ').Replace("\r", string.Empty).Trim().EnumerateRunes())
        {
            if (Rune.IsControl(rune) || rune == Rune.ReplacementChar) continue;
            if (size + rune.Utf8SequenceLength > BytesMax) break;
            size += rune.Utf8SequenceLength;
            clean.Append(rune.ToString());
        }
        return clean.ToString().Trim();
    }

    public static bool TooLong(string? text) => Encoding.UTF8.GetByteCount((text ?? string.Empty).Trim()) > BytesMax;

    // Kept on the card as "goal=1 new=0 speaks=2 world=1 jobs=0".
    public static string Write(Setup s) => string.Create(CultureInfo.InvariantCulture,
        $"goal={s.Objective} new={(s.Beginners ? 1 : 0)} speaks={s.Speaks} world={(s.WorldOnly ? 1 : 0)} jobs={(s.OnePerJob ? 1 : 0)}");

    // Null when there is none. A shared flow can hold anything, so every number is checked.
    public static Setup? Read(string? text)
    {
        var parts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var bit in (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = bit.Split('=', 2);
            if (pair.Length == 2 && int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n)) parts[pair[0]] = n;
        }
        if (!parts.TryGetValue("goal", out var goal) || goal >= Objectives.Length) return null;
        if (!parts.TryGetValue("speaks", out var speaks) || speaks is < 1 or > 15) return null;
        return new Setup(goal, parts.GetValueOrDefault("new") == 1, speaks, parts.GetValueOrDefault("world") == 1, parts.GetValueOrDefault("jobs") == 1);
    }

    public static string Say(Setup s)
    {
        var says = new List<string> { Objectives[s.Objective], string.Join(" and ", Languages.Where((_, i) => (s.Speaks & (1 << i)) != 0)) };
        if (s.Beginners) says.Add("Beginners Welcome");
        if (s.WorldOnly) says.Add("Your World Only");
        if (s.OnePerJob) says.Add("One Player per Job");
        return string.Join(", ", says);
    }
}
