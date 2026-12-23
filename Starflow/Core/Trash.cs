using System;
using System.Collections.Generic;

namespace Starflow;

[Serializable]
public sealed class DeletedFlow
{
    public DateTime When { get; set; }
    public FlowItem Flow { get; set; } = new();
}

// Deleted flows, newest first, so one can be brought back.
public static class Trash
{
    public const int Max = 20;

    public static void Put(List<DeletedFlow> trash, FlowItem flow, DateTime when)
    {
        trash.RemoveAll(d => d.Flow.Id == flow.Id);
        trash.Insert(0, new DeletedFlow { When = when, Flow = flow });
        if (trash.Count > Max) trash.RemoveRange(Max, trash.Count - Max);
    }

    // Back into the list, switched off. A flow already there keeps its place, and this one gets an ID of its own.
    public static FlowItem Restore(List<DeletedFlow> trash, List<FlowItem> flows, DeletedFlow entry)
    {
        trash.Remove(entry);
        var flow = entry.Flow;
        flow.Enabled = false;
        if (flows.Exists(f => f.Id == flow.Id)) flow.Id = Guid.NewGuid().ToString("N");
        flows.Add(flow);
        return flow;
    }
}
