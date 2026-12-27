using System;
using System.Linq;

namespace Starflow;

// Max is the top of the slider. Unknown is what to say while the game hasn't loaded it.
public sealed record Daily(string Key, string Label, string Usual, int Max, string Hint, string Unknown);

// Things that fill up, run out, or come back while you play. Starflow only counts them. No Dalamud types, so it can be tested.
public static class Dailies
{
    public const string Retainers = "retainers", Roulettes = "roulettes";
    private const string Later = "the game hasn't loaded this yet";

    public static readonly Daily[] All =
    [
        new(Retainers, "Retainers Back", ">=1", 10, "How many are back from a venture. Starflow learns the times when you open a summoning bell.", "open a summoning bell once, so Starflow knows"),
        new(Roulettes, "Roulettes Left Today", ">=1", 12, "How many of the ones you tick are not done yet.", Later),
        new("allied", "Allied Society Quests Left", ">=1", 12, "Daily quests you can still take.", Later),
        new("deliveries", "Custom Deliveries Left", ">=1", 12, "What is left this week.", Later),
        new("tomes", "Weekly Tomestones Left", ">=1", 900, "How many more you can earn this week.", Later),
        new("tails", "Wondrous Tails Seals", ">=9", 9, "Seals in your journal. It counts only while you have one that hasn't expired.", "no journal right now"),
        new("map", "Treasure Map Ready", ">=1", 1, "1 when you can gather another map, and 0 when you can't yet.", "check Timers in the game once, so it loads"),
        new("leves", "Leve Allowances", ">=95", 100, "They stop at 100.", Later),
        new("seals", "Company Seals You Have Room For", "<=5000", 90_000, "How many more you can carry.", "no Grand Company"),
        new("mgp", "MGP", ">=1000000", 9_999_999, "What you carry.", Later),
    ];

    public static readonly string[] Keys = [.. All.Select(d => d.Key)];
    public static readonly string[] Names = [.. All.Select(d => d.Label)];

    public static Daily Of(Card card) => Array.Find(All, d => d.Key == card.Option) ?? All[0];

    // An unknown number is not a no, so it counts for neither side of Not.
    public static bool Known(Card card, World world) => world.Daily(Of(card).Key, card.Extra) is not null;

    public static bool Matches(World world, Card card, string rule) =>
        world.Daily(Of(card).Key, card.Extra) is { } have && Match.Number(have, rule.Length == 0 ? Of(card).Usual : rule);

    public static string Now(World world, Card card) => world.Daily(Of(card).Key, card.Extra) is { } have ? have.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : Of(card).Unknown;

    // Retainers home by now, from the times their ventures end. 0 is one without a venture.
    public static int Back(System.Collections.Generic.IEnumerable<uint> ends, long unix) => ends.Count(e => e > 0 && e <= unix);
}
