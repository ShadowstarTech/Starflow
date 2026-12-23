using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

public enum Did
{
    Started = 0,
    Stopped = 1,
    Ran = 2,
    PutBack = 3,
    Skipped = 4,
    Failed = 5,
    Asked = 6,
}

public sealed record Activity(DateTime At, string FlowId, string Flow, Did What, string Detail, int Count = 1)
{
    public string Word => What switch { Did.PutBack => "Put Back", _ => What.ToString() };

    public string Line => $"{At:HH:mm:ss}  {Flow}: {Word}" + (Detail.Length > 0 ? $" · {Detail}" : string.Empty) + (Count > 1 ? $"  ×{Count}" : string.Empty);
}

// What each flow did, when, and why. Kept in memory for this session only, newest last.
public sealed class ActivityLog
{
    public const int Max = 400;
    private const int DetailMax = 240;
    private readonly List<Activity> lines = [];

    public IReadOnlyList<Activity> Lines => lines;
    public int Serial { get; private set; }

    public void Add(FlowItem flow, Did what, string? detail = null) => Add(DateTime.Now, flow.Id, flow.Name, what, detail);

    public void Add(DateTime at, string flowId, string flow, Did what, string? detail)
    {
        var text = (detail ?? string.Empty).Replace('\n', ' ').Trim();
        if (text.Length > DetailMax) text = text[..DetailMax] + "...";
        Serial++;
        // The same thing again counts up, so a card that keeps failing does not push the rest out.
        if (lines.Count > 0 && lines[^1] is var last && last.FlowId == flowId && last.What == what && last.Detail == text)
        {
            lines[^1] = last with { At = at, Count = last.Count + 1 };
            return;
        }
        lines.Add(new Activity(at, flowId, flow, what, text));
        if (lines.Count > Max) lines.RemoveRange(0, lines.Count - Max);
    }

    // Newest first, for one flow or all, holding every word of the search.
    public IEnumerable<Activity> Find(string? search, string? flowId = null)
    {
        var words = (search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (flowId is not null && line.FlowId != flowId) continue;
            if (words.All(w => line.Line.Contains(w, StringComparison.OrdinalIgnoreCase))) yield return line;
        }
    }

    public void Clear() => lines.Clear();
}
