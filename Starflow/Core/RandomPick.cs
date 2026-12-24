using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Starflow;

// One Do card with several values: one of them is used each time the flow starts. The card's own value is the first,
// so a version of Starflow that doesn't know the rest still has something to do. (Picks is the other kind, between cards.)
// No Dalamud types, so it can be tested.
public static class RandomPick
{
    // Whether this card, as it is set, takes more than one value.
    public static bool Can(Card card) => CardTable.Find(card.Type)?.Random?.Invoke(card) == true;

    public static bool On(Card card) => card.More is { Count: > 0 } && Pool(card).Count > 1;

    public static List<string> Pool(Card card) => Clean(Can(card) ? [First(card), .. card.More ?? []] : [First(card)]);

    public static List<string> Lines(string? text) => Clean((text ?? string.Empty).Split('\n'));

    public static void Put(Card card, IEnumerable<string> values)
    {
        var pool = Clean(values);
        var first = pool.Count > 0 ? pool[0] : string.Empty;
        if (first != First(card)) SetFirst(card, first);
        card.More = pool.Skip(1).ToList();
    }

    // Back to one value.
    public static void Off(Card card)
    {
        card.More = [];
        card.ListId = string.Empty;
    }

    // Each value as a card of its own, for anything that has to hold for all of them.
    public static IEnumerable<Card> Each(Card card) => On(card) ? Pool(card).Select(v => With(card, v)) : [card];

    // last remembers each card's pick, so three or more don't give the same one twice in a row. roll(n) gives 0 to n - 1.
    public static Card Choose(Card card, IDictionary<string, string> last, Func<int, int> roll)
    {
        if (!On(card)) return card;
        var pool = Pool(card);
        var key = Key(card);
        if (pool.Count > 2 && last.TryGetValue(key, out var before)) pool.Remove(before);
        var pick = pool[roll(pool.Count)];
        last[key] = pick;
        return With(card, pick);
    }

    // What it picked last, while that is still on the list. A new pick when there is none.
    public static Card Current(Card card, IDictionary<string, string> last, Func<int, int> roll) =>
        On(card) && last.TryGetValue(Key(card), out var now) && Pool(card).Contains(now) ? With(card, now) : Choose(card, last, roll);

    // The same card, settled on one value. It keeps its id, so errors and slots still find the card.
    public static Card With(Card card, string value)
    {
        var one = card.Same();
        Off(one);
        if (value != First(card)) SetFirst(one, value);
        return one;
    }

    private static string Key(Card card) => "value/" + card.Id;

    // A game sound is a number. Everything else is the card's text.
    private static bool ByNumber(Card card) => card.Type == CardType.Sound && Sounds.Kind(card) is Sounds.Chat or Sounds.Ui;

    private static string First(Card card) => ByNumber(card) ? card.Number > 0 ? card.Number.ToString(CultureInfo.InvariantCulture) : string.Empty : (card.Value ?? string.Empty).Trim();

    private static void SetFirst(Card card, string value)
    {
        if (ByNumber(card))
        {
            card.Number = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
            return;
        }
        card.Value = value;
        // The id kept beside a Moodle belongs to the name that was there.
        if (card.Type == CardType.Moodle) card.Extra = string.Empty;
    }

    private static List<string> Clean(IEnumerable<string?> values) =>
        values.Select(v => (v ?? string.Empty).Trim()).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();
}
