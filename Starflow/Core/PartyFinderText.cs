using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Starflow;

// What the Party Finder Text card fills in on the recruitment form: the comment, and the choices you kept with it.
// The password is left alone. No Dalamud types, so it can be tested.
public static class PartyFinderText
{
    // The game keeps the comment in 192 bytes, with one for the end. Some letters take more than one.
    public const int BytesMax = 191;

    public static readonly string[] Objectives = ["No Objective", "Duty Completion", "Practice", "Loot"];
    public static readonly string[] Languages = ["Japanese", "English", "German", "French"];

    // Objective is a place in Objectives. Speaks has one bit for each of Languages.
    public sealed record Setup(int Objective, bool Beginners, int Speaks, bool WorldOnly, bool OnePerJob);

    // The part of the form about the duty, as the game had it. Numbering says how the game counts Id: 2 for a duty of the
    // Duty Finder. Roles are who each spot is open to, kept for one party only.
    public sealed record Goal(int Category, int Id, int Numbering, int Spots, int Parties, ulong[] Roles);

    // In the order of the game's own numbers for them.
    public static readonly string[] Categories =
    [
        "No Duty", "Duty Roulette", "Dungeons", "Guildhests", "Trials", "Raids", "High-End Duty", "PvP", "Gold Saucer", "FATEs", "Treasure Hunt",
        "The Hunt", "Gathering Forays", "Deep Dungeons", "Field Operations", "Variant and Criterion Dungeons",
    ];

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

    // "cat=5 duty=777 count=2 spots=8 parties=1 roles=1f.1f".
    public static string Write(Goal g) => string.Create(CultureInfo.InvariantCulture, $"cat={g.Category} duty={g.Id} count={g.Numbering} spots={g.Spots} parties={g.Parties}")
        + (g.Roles.Length == 0 ? string.Empty : " roles=" + string.Join('.', g.Roles.Select(r => r.ToString("x", CultureInfo.InvariantCulture))));

    // Both live on the same card.
    public static string Join(Setup? setup, Goal? duty) => $"{(setup is null ? string.Empty : Write(setup))} {(duty is null ? string.Empty : Write(duty))}".Trim();

    private static Dictionary<string, string> Parts(string? text)
    {
        var parts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var bit in (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (bit.Split('=', 2) is { Length: 2 } pair) parts[pair[0]] = pair[1];
        }
        return parts;
    }

    private static int Whole(string? text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;

    public static Goal? ReadDuty(string? text)
    {
        var parts = Parts(text);
        int Of(string key) => Whole(parts.GetValueOrDefault(key));
        var (category, id, count, spots, parties) = (Of("cat"), Of("duty"), Of("count"), Of("spots"), Of("parties"));
        if (category < 0 || category >= Categories.Length || id is < 0 or > ushort.MaxValue || count is < 0 or > 3 || spots is < 1 or > 8 || parties is not (1 or 3 or 6)) return null;
        // Without a duty there is nothing to count.
        if (id == 0) count = 0;
        var roles = new List<ulong>();
        if (parties == 1 && parts.TryGetValue("roles", out var written))
        {
            foreach (var bit in written.Split('.'))
            {
                if (!ulong.TryParse(bit, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var role)) return null;
                roles.Add(role);
            }
            if (roles.Count != spots) return null;
        }
        return new Goal(category, id, count, spots, parties, [.. roles]);
    }

    public static string Say(Goal g) => g.Numbering == 2 && Eval.DutyName((uint)g.Id) is { Length: > 0 } name ? name : Categories[g.Category];

    // Null when there is none. A shared flow can hold anything, so every number is checked.
    public static Setup? Read(string? text)
    {
        var parts = Parts(text).ToDictionary(p => p.Key, p => Whole(p.Value), StringComparer.Ordinal);
        if (!parts.TryGetValue("goal", out var goal) || goal < 0 || goal >= Objectives.Length) return null;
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
