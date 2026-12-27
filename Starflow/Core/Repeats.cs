using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Every So Often: true for a moment each time that long has passed. The time runs while the cards it is with are true,
// so "every 30 minutes" with "in town" starts over when you leave. No Dalamud types, so it can be tested.
public sealed class Repeats
{
    public const int Usual = 1_800_000, Least = 5_000;

    private readonly Dictionary<string, TimeSpan> since = new(StringComparer.Ordinal);
    private TimeSpan now;

    public static bool IsOne(Card card) => card.Type == CardType.Every;
    public static TimeSpan Length(Card card) => TimeSpan.FromMilliseconds(card.WaitMs > 0 ? Math.Max(Least, card.WaitMs) : Usual);

    // Stays true shorter than the time between, so it always goes false again.
    private static double Stays(Card card) => Math.Min(CardTable.Seconds(card), Length(card).TotalSeconds / 2);

    public void Look(FlowItem flow, Section section, World world, TimeSpan clock)
    {
        now = clock;
        var cards = flow.Active(section);
        if (!cards.Exists(IsOne)) return;
        var join = section == Section.Until ? flow.UntilJoin : flow.WhenJoin;
        foreach (var part in Eval.Sides(cards))
        {
            if (!part.Exists(IsOne)) continue;
            var others = part.Where(c => !IsOne(c) && !Steps.IsOne(c)).ToList();
            var runs = join == Join.Any || others.Count == 0 || Eval.Holds(others, join, world);
            foreach (var card in part.Where(IsOne))
            {
                if (!runs) since.Remove(card.Id);
                else since.TryAdd(card.Id, clock);
            }
        }
    }

    public (bool On, string Say)? Of(Card card)
    {
        if (!since.TryGetValue(card.Id, out var from)) return null;
        var (passed, length) = ((now - from).TotalSeconds, Length(card).TotalSeconds);
        var on = passed >= length && passed % length < Stays(card);
        return (on, on ? "it is time" : $"next in {Timing.Say(Math.Ceiling(length - passed % length))}");
    }

    public void Forget(FlowItem flow, Section? only = null)
    {
        if (since.Count == 0) return;
        foreach (var card in flow.Cards)
            if (IsOne(card) && (only is null || card.Section == only)) since.Remove(card.Id);
    }

    public void Clear() => since.Clear();
}
