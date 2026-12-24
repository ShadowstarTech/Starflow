using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Random picks. Do and After cards that share a letter are one group, and one card of each group runs.
// No Dalamud types, so it can be tested.
public static class Picks
{
    public const int WeightMax = 10;
    public static readonly string[] Groups = ["A", "B", "C", "D"];

    public static string Group(Card card) => (card.Pick ?? string.Empty).Trim().ToUpperInvariant();

    public static int Weight(Card card) => Math.Clamp(card.Weight, 1, WeightMax);

    // The cards that run this time, in their own order. last remembers each group's pick, so a group of three or more
    // does not pick the same card twice in a row. roll(n) gives 0 to n - 1.
    public static List<Card> Choose(List<Card> cards, IDictionary<string, string> last, string scope, Func<int, int> roll)
    {
        var chosen = new Dictionary<string, Card>(StringComparer.Ordinal);
        foreach (var group in cards.Where(c => Group(c).Length > 0).GroupBy(Group))
        {
            var key = scope + "/" + group.Key;
            var pool = group.ToList();
            if (pool.Count > 2 && last.TryGetValue(key, out var before)) pool.RemoveAll(c => c.Id == before);
            var at = roll(pool.Sum(Weight));
            var pick = pool[^1];
            foreach (var card in pool)
            {
                at -= Weight(card);
                if (at >= 0) continue;
                pick = card;
                break;
            }
            chosen[group.Key] = pick;
            last[key] = pick.Id;
        }
        return cards.FindAll(c => Group(c) is not { Length: > 0 } g || chosen[g] == c);
    }

    // How likely a card is, for the editor and the dry run: "1 in 3" or "25%".
    public static string Odds(List<Card> cards, Card card)
    {
        var pool = cards.FindAll(c => !c.Off && Group(c) == Group(card));
        var total = pool.Sum(Weight);
        if (total == 0 || !pool.Contains(card)) return "not in the pick";
        return pool.TrueForAll(c => Weight(c) == Weight(card)) ? $"1 in {pool.Count}" : $"{Weight(card) * 100 / total}%";
    }

    // Whether a section runs all of its cards, picks one, or mixes the two.
    public static string Mode(List<Card> cards)
    {
        var groups = cards.Select(Group).Distinct().ToList();
        return groups.Count == 0 || groups is [""] ? "All of These" : groups.Count == 1 ? "One at Random" : "Some at Random";
    }
}
