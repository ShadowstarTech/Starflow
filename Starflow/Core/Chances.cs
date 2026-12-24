using System;
using System.Collections.Generic;

namespace Starflow;

// The Chance card. It rolls once each time the other cards beside it come true, and that roll stands until they are
// false again, so a flow is not rolled for over and over while it waits. No Dalamud types, so it can be tested.
public sealed class Chances
{
    private readonly Dictionary<string, (bool Hit, TimeSpan At)> rolls = new(StringComparer.Ordinal);

    public static int Percent(Card card) => Math.Clamp(card.Number, 1, 100);

    // Nothing beside it to set off a roll: it is the only card, or any card will do.
    public static bool Alone(FlowItem flow, Section section) =>
        (section == Section.Until ? flow.UntilJoin : flow.WhenJoin) == Join.Any || !flow.Active(section).Exists(c => c.Type != CardType.Chance);

    // Whether the last roll was a hit, or null when there is none.
    public bool? Hit(Card card) => rolls.TryGetValue(card.Id, out var roll) ? roll.Hit : null;

    // Before a section is checked. keep holds on to a roll while the flow waits out Hold to Stop. roll(n) gives 0 to n - 1.
    public void Look(FlowItem flow, Section section, World world, TimeSpan clock, bool keep, Func<int, int> roll)
    {
        var cards = flow.Active(section);
        if (!cards.Exists(c => c.Type == CardType.Chance)) return;
        var open = Alone(flow, section) || cards.TrueForAll(c => c.Type == CardType.Chance || Eval.CardMatches(c, world));
        foreach (var card in cards)
        {
            if (card.Type != CardType.Chance) continue;
            if (!open)
            {
                if (!keep) rolls.Remove(card.Id);
                continue;
            }
            if (rolls.TryGetValue(card.Id, out var last) && (card.WaitMs <= 0 || clock - last.At < TimeSpan.FromMilliseconds(card.WaitMs))) continue;
            rolls[card.Id] = (roll(100) < Percent(card), clock);
        }
    }

    public void Forget(FlowItem flow, Section? only = null)
    {
        foreach (var card in flow.Cards)
            if (only is null || card.Section == only) rolls.Remove(card.Id);
    }

    public void Clear() => rolls.Clear();
}
