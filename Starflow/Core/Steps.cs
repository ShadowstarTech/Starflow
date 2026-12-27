using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// How Many Times and In Order. Both look at the cards beside them over time, so the engine keeps the count.
// Something counts when it comes true, so what was already true when the flow was switched on does not.
// No Dalamud types, so it can be tested.
public sealed class Steps
{
    public const int UsualTimes = 3, UsualWindow = 600_000, UsualWithin = 30_000;

    private sealed class State
    {
        public required bool[] Was { get; set; }
        // How many parts have happened, in order.
        public int At { get; set; }
        public TimeSpan Since { get; set; }
        public bool Whole { get; set; }
        public bool On { get; set; }
        public List<TimeSpan> Hits { get; } = [];
    }

    private readonly Dictionary<string, State> states = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (bool On, string Say)> said = new(StringComparer.Ordinal);
    private readonly Repeats repeats = new();

    public static bool IsOne(Card card) => card.Type is CardType.Times or CardType.InOrder;
    public static bool In(IReadOnlyList<Card> cards) => cards.Any(IsOne);
    public static int Need(Card card) => Math.Clamp(card.Number, 2, 100);
    public static TimeSpan Window(Card card) => TimeSpan.FromMilliseconds(card.WaitMs > 0 ? card.WaitMs : card.Type == CardType.Times ? UsualWindow : UsualWithin);

    // Nothing for this card to count, or nothing on one side of it.
    public static bool Alone(FlowItem flow, Section section, Card card)
    {
        var cards = flow.Active(section);
        if (card.Type == CardType.Times) return cards.All(IsOne);
        var at = cards.IndexOf(card);
        return at >= 0 && (cards.Take(at).All(IsOne) || cards.Skip(at + 1).All(IsOne));
    }

    // Whether the section holds, or null when it has neither card.
    public bool? Holds(FlowItem flow, Section section) =>
        !In(flow.Active(section)) ? null : states.TryGetValue(Key(flow, section), out var state) && state.On;

    public (bool On, string Say)? Of(Card card) => Repeats.IsOne(card) ? repeats.Of(card) : said.TryGetValue(card.Id, out var now) ? now : null;

    // Before a section is checked, each time.
    public void Look(FlowItem flow, Section section, World world, TimeSpan clock)
    {
        // First, because the cards below can be counting one of those.
        repeats.Look(flow, section, world, clock);
        var cards = flow.Active(section);
        var key = Key(flow, section);
        if (!In(cards)) { states.Remove(key); return; }

        var (parts, gates) = Split(cards);
        if (parts.Count == 0) return;
        var join = section == Section.Until ? flow.UntilJoin : flow.WhenJoin;
        var now = parts.Select(p => Eval.Holds(p, join, world)).ToArray();
        if (!states.TryGetValue(key, out var state) || state.Was.Length != now.Length) { states[key] = new State { Was = now }; Say(cards, gates, states[key], clock); return; }

        var rose = now.Select((n, i) => n && !state.Was[i]).ToArray();
        state.Was = now;
        var before = state.Whole;
        if (parts.Count == 1) state.Whole = now[0];
        else
        {
            // Done, and the last part is over: from the top.
            if (state.At == parts.Count && !now[^1]) state.At = 0;
            if (state.At > 0 && state.At < parts.Count && clock - state.Since > Window(gates[state.At - 1])) state.At = 0;
            // The first part again, before anything came of it: the time starts over.
            if (state.At <= 1 && rose[0]) (state.At, state.Since) = (1, clock);
            while (state.At > 0 && state.At < parts.Count && rose[state.At]) (state.At, state.Since) = (state.At + 1, clock);
            state.Whole = state.At == parts.Count;
        }

        if (cards.Find(c => c.Type == CardType.Times) is { } times)
        {
            state.Hits.RemoveAll(h => clock - h > Window(times));
            var hit = state.Whole && !before;
            if (hit) state.Hits.Add(clock);
            if (!state.Whole) state.On = false;
            else if (hit && state.Hits.Count >= Need(times))
            {
                state.On = true;
                state.Hits.Clear();
            }
        }
        else state.On = state.Whole;
        Say(cards, gates, state, clock);
    }

    public void Forget(FlowItem flow, Section? only = null)
    {
        repeats.Forget(flow, only);
        if (states.Count == 0) return;
        foreach (var section in new[] { Section.When, Section.Until })
            if (only is null || only == section) states.Remove(Key(flow, section));
        foreach (var card in flow.Cards)
            if (IsOne(card) && (only is null || card.Section == only)) said.Remove(card.Id);
    }

    public void Clear()
    {
        states.Clear();
        said.Clear();
        repeats.Clear();
    }

    private void Say(List<Card> cards, List<Card> gates, State state, TimeSpan clock)
    {
        if (cards.Find(c => c.Type == CardType.Times) is { } times)
            said[times.Id] = (state.On, state.On ? "it happened often enough" : $"{state.Hits.Count} of {Need(times)} so far");
        for (var i = 0; i < gates.Count; i++)
        {
            var left = Window(gates[i]) - (clock - state.Since);
            said[gates[i].Id] = (state.At > i + 1, state.At > i + 1 ? "the next part came in time" : state.At == i + 1 ? $"waiting for the next part, {Timing.Say(Math.Ceiling(Math.Max(0, left.TotalSeconds)))} left" : "waiting for the part above");
        }
    }

    // The cards between In Order cards, and the In Order card after each part but the last. One with nothing beside it is skipped.
    private static (List<List<Card>> Parts, List<Card> Gates) Split(List<Card> cards)
    {
        var parts = new List<List<Card>>();
        var gates = new List<Card>();
        var part = new List<Card>();
        Card? gate = null;
        foreach (var card in cards)
        {
            if (card.Type == CardType.Times) continue;
            if (card.Type == CardType.InOrder)
            {
                if (part.Count > 0) { parts.Add(part); part = []; gate = card; }
                continue;
            }
            if (part.Count == 0 && gate is not null) { gates.Add(gate); gate = null; }
            part.Add(card);
        }
        if (part.Count > 0) parts.Add(part);
        return (parts, gates);
    }

    private static string Key(FlowItem flow, Section section) => flow.Id + section;
}
