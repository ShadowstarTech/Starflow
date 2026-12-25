using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Things the game does by the clock, the same for everyone: resets, boats, and Gold Saucer events.
// No Dalamud types, so it can be tested.
public static class GameTimes
{
    private const long Minute = 60, Hour = 3600, Day = 86400, Week = 7 * Day;

    // 16 December 2026, 15:00 UTC. Entries have opened every nine days since May 2022.
    private const long Lottery = 1797433200;
    private const string HousingEntry = "Housing Lottery Entry";

    // Every: seconds from one to the next. First: seconds after Thursday 1 January 1970, 00:00 UTC. Lasts: how long it stays open, or 0 for a moment.
    public sealed record GameTime(string Key, string Label, string Group, long Every, long First, long Lasts, string Hint)
    {
        // For the ones that differ: First for Japan, North America, Europe, and Oceania.
        public long[]? ByRegion { get; init; }
        // With the times of one region, or null when that isn't known.
        public GameTime? In(int region) => ByRegion is null ? this : region >= 1 && region <= ByRegion.Length ? this with { First = ByRegion[region - 1] } : null;
        public long Next(long unix) => unix + Every - Gone(unix);
        // Seconds since it last came around.
        public long Gone(long unix) => ((unix - First) % Every + Every) % Every;
    }

    public static readonly GameTime[] All =
    [
        new("daily", "Daily Reset", "Resets", Day, 15 * Hour, 0, "15:00 UTC. Roulettes and allied society quests."),
        new("weekly", "Weekly Reset", "Resets", Week, 5 * Day + 8 * Hour, 0, "Tuesday, 08:00 UTC. Raid loot, tomestone limits, and the challenge log."),
        new("company", "Grand Company Reset", "Resets", Day, 20 * Hour, 0, "20:00 UTC. Supply and provisioning, and squadron training."),
        new("leves", "Levequest Allowances", "Resets", 12 * Hour, 0, 0, "00:00 and 12:00 UTC. Three more allowances."),
        new("cosmic", "Cosmic Exploration Reset", "Resets", Day, 9 * Hour, 0, "09:00 UTC. Daily objectives."),
        new("ocean", "Ocean Fishing Boarding", "Events", 2 * Hour, 0, 15 * Minute, "Every two hours, open for 15 minutes in Limsa Lominsa."),
        new("gate", "Gold Saucer GATE", "Events", 20 * Minute, 0, 0, "On the hour, and at 20 and 40 minutes past."),
        new("fashion", "Fashion Report Judging", "Events", Week, Day + 8 * Hour, 4 * Day, "From Friday to Tuesday, 08:00 UTC."),
        new("cactpot", "Jumbo Cactpot Drawing", "Events", Week, 0, 0, "Once a week, on Saturday evening where your home world is.")
            { ByRegion = [2 * Day + 12 * Hour, 3 * Day + 2 * Hour, 2 * Day + 19 * Hour, 2 * Day + 9 * Hour] },
        new("housing", HousingEntry, "Events", 9 * Day, Lottery, 5 * Day, "Five days, from 15:00 UTC. The placard in game has the last word."),
        new("housing-results", "Housing Lottery Results", "Events", 9 * Day, Lottery + 5 * Day, 4 * Day, "The four days after entries close."),
    ];

    public const string Soon = "soon";
    public const string On = "on";
    public static readonly string[] WhenKeys = [Soon, On];
    public static readonly string[] WhenNames = ["Coming Up", "Just Started, or Open Now"];
    public const int MinutesUsual = 10;

    public static GameTime? Find(string key) => All.FirstOrDefault(t => t.Key.Equals(key.Trim().TrimStart('='), StringComparison.OrdinalIgnoreCase));

    public static string Label(string key) => Find(key)?.Label ?? key;

    public static int Minutes(Card card) => card.Number > 0 ? card.Number : MinutesUsual;

    // Region is the one your home world is in, as the game numbers them.
    public static bool Matches(Card card, long unix, int region = 0) => Eval.Words(card.Value).Any(k => Find(k)?.In(region) is { } time && (card.Option == On
        ? time.Gone(unix) < Math.Max(time.Lasts, time.Lasts > 0 ? 0 : Minutes(card) * Minute)
        : time.Next(unix) - unix <= Minutes(card) * Minute));

    // "2 d 4 h", "3 h 12 min", "8 min". Rounded up, so it says 1 min until it happens.
    public static string Until(long seconds)
    {
        var minutes = (seconds + 59) / 60;
        var (days, hours) = (minutes / 1440, minutes / 60 % 24);
        return days > 0 ? hours > 0 ? $"{days} d {hours} h" : $"{days} d"
            : hours > 0 ? minutes % 60 > 0 ? $"{hours} h {minutes % 60} min" : $"{hours} h"
            : $"{minutes} min";
    }

    public static string Until(string key, long unix, int region = 0) => Find(key)?.In(region) is { } time ? Until(time.Next(unix) - unix) : string.Empty;

    // "Entries close in 2 d 4 h", or when they open again.
    public static string Housing(long unix)
    {
        var entry = Find("housing")!;
        var gone = entry.Gone(unix);
        return gone < entry.Lasts ? $"Entries close in {Until(entry.Lasts - gone)}" : $"Entries open in {Until(entry.Next(unix) - unix)}";
    }

    // For the details panel: each one the card has, or the next few.
    public static string Now(Card card, long unix, int region = 0)
    {
        var picked = Eval.Words(card.Value).Select(Find).OfType<GameTime>().ToList();
        if (picked.Count == 0) picked = [.. All];
        picked = [.. picked.Select(t => t.In(region)).OfType<GameTime>()];
        if (picked.Count == 0) return "your home world isn't known yet";
        return string.Join(", ", picked.OrderBy(t => t.Next(unix)).Take(3).Select(t => (t.Lasts > 0 && t.Gone(unix) < t.Lasts ? $"{t.Label} is open for {Until(t.Lasts - t.Gone(unix))} more" : $"{t.Label} in {Until(t.Next(unix) - unix)}")));
    }
}
