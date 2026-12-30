using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// How long each flow takes to check, evened out over the last checks.
public sealed class FlowCosts
{
    private readonly Dictionary<string, double> each = new(StringComparer.Ordinal);

    public void Add(string flowId, double ms) => each[flowId] = each.TryGetValue(flowId, out var was) ? was * 0.9 + ms * 0.1 : ms;

    public void Forget(string flowId) => each.Remove(flowId);

    public double Of(string flowId) => each.GetValueOrDefault(flowId);

    // The most first. Flows that are gone are left out.
    public List<(FlowItem Flow, double Ms)> Top(IEnumerable<FlowItem> flows, int most) =>
        [.. flows.Where(f => each.ContainsKey(f.Id)).Select(f => (f, each[f.Id])).OrderByDescending(p => p.Item2).Take(most)];

    // What a flow makes Starflow follow all the time, in words.
    public static string Follows(FlowItem flow)
    {
        var need = Following.For([flow]);
        return string.Join(", ", Names.Where(n => (need & n.Track) != 0).Select(n => n.Say));
    }

    private static readonly (Tracks Track, string Say)[] Names =
    [
        (Tracks.Hurt, "hits you take"), (Tracks.Health, "health around you"), (Tracks.Friends, "your friend list"), (Tracks.Moodles, "Moodles"), (Tracks.Screen, "messages on screen"),
        (Tracks.Windows, "plugin windows"), (Tracks.Looks, "your look"), (Tracks.Sync, "pair requests"), (Tracks.Items, "your bags"),
    ];
}
