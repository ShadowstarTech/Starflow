using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One thing worth a look. Bad is something that keeps a flow or a card from working.
public sealed record Trouble(FlowItem Flow, string Say, bool Bad);

// The Checkup tab: goes through the flows that are switched on. No Dalamud types, so it can be tested.
public static class Checkup
{
    // loaded: null for a plugin that isn't installed. error: what went wrong the last time a card ran.
    public static List<Trouble> Look(IReadOnlyList<FlowItem> flows, Func<string, bool?> loaded, Func<string, string?> error)
    {
        var list = new List<Trouble>();
        foreach (var flow in flows.Where(f => f.Enabled))
        {
            foreach (var gap in Catalog.Missing(flow)) list.Add(new(flow, gap, true));
            var on = flow.Cards.FindAll(c => !c.Off);
            foreach (var name in on.Where(c => c.Type is not (CardType.PluginSet or CardType.PluginRead)).SelectMany(Catalog.PluginsOf).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (loaded(name) is not { } running) list.Add(new(flow, $"needs {name}, which isn't installed", true));
                else if (!running && !on.Exists(c => c.Type == CardType.PluginSet && c.Value.Equals(name, StringComparison.OrdinalIgnoreCase))) list.Add(new(flow, $"needs {name}, which is off", true));
            }
            foreach (var card in on)
            {
                if (error(card.Id) is { } wrong) list.Add(new(flow, $"{card.Title}: {wrong}", true));
                foreach (var other in Catalog.AlsoChange(flow, card, flows).Where(o => o.Priority == flow.Priority && string.CompareOrdinal(flow.Id, o.Id) < 0))
                    list.Add(new(flow, $"{card.Title} is also changed by {other.Name}, with the same priority. When both are on, the one that starts last wins", false));
            }
            var steps = flow.Active(Section.Do);
            var again = steps.FindIndex(c => c.Type == CardType.Again && c.Number <= 0);
            if (again >= 0 && again < steps.Count - 1) list.Add(new(flow, "has cards below a Do Again that goes on until the flow stops, so they don't run", false));
        }
        return list;
    }
}

// A flow in plain words, to paste in a chat or a post.
public static class Words
{
    public static string Say(FlowItem flow)
    {
        var lines = new List<string> { flow.Name };
        if (!string.IsNullOrWhiteSpace(flow.Notes)) lines.Add(flow.Notes.Trim());
        Add("When", Section.When, flow.WhenJoin == Join.All ? " and " : " or ");
        Add("Do", Section.Do, ", then ");
        Add("Until", Section.Until, flow.UntilJoin == Join.All ? " and " : " or ");
        Add("After", Section.After, ", then ");
        if (flow.Active(Section.Do).Exists(CardType.IsSlotted)) lines.Add(flow.OnStop == StopMode.Keep ? "When it stops, things stay as they are." : "When it stops, things go back to how they were.");
        var needs = flow.Cards.Where(c => !c.Off).SelectMany(Catalog.PluginsOf).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (needs.Count > 0) lines.Add("Needs: " + string.Join(", ", needs));
        return string.Join('\n', lines);

        void Add(string name, Section section, string between)
        {
            var cards = flow.Active(section);
            if (cards.Count == 0) return;
            var text = string.Empty;
            foreach (var card in cards)
            {
                var mark = card.Type == CardType.Or;
                text += mark ? ", or else " : (text.Length == 0 || text.EndsWith(", or else ", StringComparison.Ordinal) ? string.Empty : between) + card.Label;
            }
            lines.Add($"{name}: {text}");
        }
    }
}
