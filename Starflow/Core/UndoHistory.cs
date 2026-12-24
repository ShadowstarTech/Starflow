using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Starflow;

// Undo and redo for the flow list: what every flow looked like before and after each change. Kept until the game closes.
// Turning a flow on or off is not a step, so undoing an edit does not start or stop one.
// No Dalamud types, so it can be tested.
public sealed class UndoHistory
{
    public const int Max = 50;

    // One change. FlowId and CardId say where it was, so the window can show it.
    public sealed record Step(string What, string FlowId, string CardId);

    private sealed record Kept(string Id, string Json, bool On);
    private sealed record Picture(IReadOnlyList<Kept> Flows, IReadOnlyList<string> Folders, string Lists);

    private readonly List<(Picture Before, Picture After, Step Step)> undo = [];
    private readonly List<(Picture Before, Picture After, Step Step)> redo = [];
    private Picture? current;

    public Step? NextUndo => undo.Count > 0 ? undo[^1].Step : null;
    public Step? NextRedo => redo.Count > 0 ? redo[^1].Step : null;

    // Compares the flows with the last time. A difference is one step.
    public void Note(List<FlowItem> flows, List<string> folders, List<SavedList>? lists = null)
    {
        var now = Take(flows, folders, lists);
        if (current is { } before && !Same(before, now))
        {
            undo.Add((before, now, Describe(before, now)));
            if (undo.Count > Max) undo.RemoveAt(0);
            redo.Clear();
        }
        current = now;
    }

    // Gone is called for a flow that is about to leave the list, back for one that returns to it.
    public Step? Undo(List<FlowItem> flows, List<string> folders, Action<FlowItem> gone, Action<FlowItem> back, List<SavedList>? lists = null)
    {
        Note(flows, folders, lists);
        if (undo.Count == 0) return null;
        var last = undo[^1];
        undo.RemoveAt(undo.Count - 1);
        redo.Add(last);
        Put(last.Before, flows, folders, gone, back, lists);
        return last.Step;
    }

    public Step? Redo(List<FlowItem> flows, List<string> folders, Action<FlowItem> gone, Action<FlowItem> back, List<SavedList>? lists = null)
    {
        Note(flows, folders, lists);
        if (redo.Count == 0) return null;
        var next = redo[^1];
        redo.RemoveAt(redo.Count - 1);
        undo.Add(next);
        Put(next.After, flows, folders, gone, back, lists);
        return next.Step;
    }

    private void Put(Picture target, List<FlowItem> flows, List<string> folders, Action<FlowItem> gone, Action<FlowItem> back, List<SavedList>? lists = null)
    {
        var left = flows.ToList();
        var list = new List<FlowItem>();
        foreach (var kept in target.Flows)
        {
            var flow = left.Find(f => f.Id == kept.Id);
            if (flow is not null)
            {
                left.Remove(flow);
                if (Write(flow) != kept.Json) Fill(flow, Read(kept));
            }
            else
            {
                flow = Read(kept);
                back(flow);
            }
            list.Add(flow);
        }
        foreach (var flow in left) gone(flow);
        flows.Clear();
        flows.AddRange(list);
        folders.Clear();
        folders.AddRange(target.Folders);
        if (lists is not null)
        {
            lists.Clear();
            lists.AddRange(ReadLists(target.Lists));
        }
        current = Take(flows, folders, lists);
    }

    private Picture Take(List<FlowItem> flows, List<string> folders, List<SavedList>? lists) =>
        new(flows.ConvertAll(f =>
        {
            var json = Write(f);
            // The same text is shared between steps, so fifty of them stay small.
            return new Kept(f.Id, current?.Flows.FirstOrDefault(k => k.Id == f.Id && k.Json == json)?.Json ?? json, f.Enabled);
        }), folders.ToList(), JsonSerializer.Serialize(lists ?? []));

    private static bool Same(Picture a, Picture b) =>
        a.Lists == b.Lists && a.Folders.SequenceEqual(b.Folders) && a.Flows.Select(f => (f.Id, f.Json)).SequenceEqual(b.Flows.Select(f => (f.Id, f.Json)));

    private static string Write(FlowItem flow)
    {
        var node = JsonSerializer.SerializeToNode(flow)!.AsObject();
        node.Remove(nameof(FlowItem.Enabled));
        return node.ToJsonString();
    }

    private static FlowItem Read(Kept kept)
    {
        var flow = JsonSerializer.Deserialize<FlowItem>(kept.Json)!;
        flow.Enabled = kept.On;
        return flow;
    }

    // Into the flow that is already there, and with the cards that did not change left as they are, because a running
    // flow holds on to both.
    private static void Fill(FlowItem flow, FlowItem from)
    {
        var on = flow.Enabled;
        var cards = from.Cards.ConvertAll(c => flow.Cards.Find(have => have.Id == c.Id && Text(have) == Text(c)) ?? c);
        foreach (var property in typeof(FlowItem).GetProperties().Where(p => p.CanRead && p.CanWrite)) property.SetValue(flow, property.GetValue(from));
        flow.Cards = cards;
        flow.Enabled = on;
    }

    private static List<SavedList> ReadLists(string json) => JsonSerializer.Deserialize<List<SavedList>>(json) ?? [];

    private static string Text(Card card) => JsonSerializer.Serialize(card);

    private static Step Describe(Picture before, Picture after)
    {
        var added = after.Flows.Where(a => before.Flows.All(b => b.Id != a.Id)).ToList();
        var removed = before.Flows.Where(b => after.Flows.All(a => a.Id != b.Id)).ToList();
        var changed = after.Flows.Where(a => before.Flows.Any(b => b.Id == a.Id && b.Json != a.Json)).ToList();
        if (before.Lists != after.Lists && added.Count + removed.Count == 0)
        {
            var (old, fresh) = (ReadLists(before.Lists), ReadLists(after.Lists));
            var at = changed.Count > 0 ? changed[0].Id : string.Empty;
            if (fresh.Find(l => old.All(o => o.Id != l.Id)) is { } made) return new Step($"save the list {made.Name}", at, string.Empty);
            if (old.Find(l => fresh.All(f => f.Id != l.Id)) is { } lost) return new Step($"delete the list {lost.Name}", at, string.Empty);
            var edit = fresh.Find(l => old.Find(o => o.Id == l.Id) is { } was && (was.Name != l.Name || !was.Values.SequenceEqual(l.Values)));
            return new Step($"change the list {edit?.Name}".TrimEnd(), at, string.Empty);
        }
        if (added.Count + removed.Count + changed.Count == 0) return new Step("change the folders", string.Empty, string.Empty);
        if (added.Count == 1 && removed.Count + changed.Count == 0) return new Step($"add {Read(added[0]).Name}", added[0].Id, string.Empty);
        if (removed.Count == 1 && added.Count + changed.Count == 0) return new Step($"delete {Read(removed[0]).Name}", removed[0].Id, string.Empty);
        if (changed.Count != 1 || added.Count + removed.Count > 0)
        {
            var count = added.Count + removed.Count + changed.Count;
            return new Step(removed.Count + changed.Count == 0 ? $"add {count} flows" : added.Count + changed.Count == 0 ? $"delete {count} flows" : $"change {count} flows", string.Empty, string.Empty);
        }

        var now = Read(changed[0]);
        var was = Read(before.Flows.First(b => b.Id == now.Id));
        var gone = was.Cards.Where(c => now.Cards.All(n => n.Id != c.Id)).ToList();
        var come = now.Cards.Where(c => was.Cards.All(w => w.Id != c.Id)).ToList();
        var edited = now.Cards.Where(c => was.Cards.Find(w => w.Id == c.Id) is { } old && Text(old) != Text(c)).ToList();
        return (gone.Count, come.Count, edited.Count) switch
        {
            (1, 0, 0) => One("delete", gone[0]),
            (0, 1, 0) => One("add", come[0]),
            (0, 0, 1) => One("change", edited[0]),
            _ => new Step($"change {now.Name}", now.Id, string.Empty),
        };

        Step One(string did, Card card) => new($"{did} {CardTable.Clip(Catalog.Label(card))} in {now.Name}", now.Id, card.Id);
    }
}
