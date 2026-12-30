using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Greet Once: true for one player at a time, and once a night for each. No Dalamud types, so it can be tested.
public sealed class Greets
{
    public const int StaysUsual = 10, RangeUsual = 10;
    // Off for this long between two players, so the flow stops and starts again for the next one.
    private const double Between = 2;
    private static readonly TimeSpan NightOver = TimeSpan.FromHours(6);

    private sealed class Book
    {
        public readonly Dictionary<int, DateTime> Done = [];
        public string Who = string.Empty;
        public DateTime At;
    }

    private readonly Dictionary<string, Book> books = new(StringComparer.Ordinal);

    public static double Stays(Card card) => card.WaitMs <= 0 ? StaysUsual : card.WaitMs / 1000d;

    // Who it is about right now, or null. near is closest first.
    public string? Next(string cardId, IEnumerable<string> near, double stays, DateTime now)
    {
        if (!books.TryGetValue(cardId, out var book)) return near.FirstOrDefault();
        var since = (now - book.At).TotalSeconds;
        if (since < stays) return book.Who;
        if (since < stays + Between) return null;
        return near.FirstOrDefault(who => !book.Done.TryGetValue(Key(who), out var at) || now - at > NightOver);
    }

    public string? Next(World w, Card card) => Next(card.Id, People.Near(w, card).Select(p => p.Key), Stays(card), w.Now);

    // The flow started for this player, or you said no to it.
    public void Mark(string cardId, string who, DateTime now)
    {
        if (!books.TryGetValue(cardId, out var book)) books[cardId] = book = new Book();
        (book.Who, book.At) = (who, now);
        book.Done[Key(who)] = now;
    }

    public int Count => books.Values.Sum(b => b.Done.Count);

    public void Clear() => books.Clear();

    private static int Key(string who) => string.GetHashCode(who, StringComparison.Ordinal);
}
