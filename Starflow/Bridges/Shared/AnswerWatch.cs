using System;
using System.Collections.Generic;

namespace Starflow;

// Remembers what a plugin answered last, for a card that waits until the answer is different.
// No Dalamud types, so it can be tested.
public sealed class AnswerWatch
{
    // Not looked at for this long, and the next answer is a new start, not a change.
    public const long Stale = 30_000;
    private readonly Dictionary<string, (string Answer, long Seen, long? Changed)> known = new(StringComparer.Ordinal);

    // Seconds since it last changed, or null when it hasn't.
    public double? Ago(string key, string answer, long now)
    {
        if (!known.TryGetValue(key, out var last) || now - last.Seen > Stale)
        {
            if (known.Count > 200) known.Clear();
            known[key] = (answer, now, null);
            return null;
        }
        var changed = last.Answer == answer ? last.Changed : now;
        known[key] = (answer, now, changed);
        return changed is { } at ? (now - at) / 1000d : null;
    }
}
