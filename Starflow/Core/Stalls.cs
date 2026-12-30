using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Starflow;

// The longest single waits Starflow has caused since it loaded, by part, so a stall can be traced. Costs next to nothing when nothing is slow.
public static class Stalls
{
    public sealed record Stall(string Part, double Ms, int Times);

    // Shorter than this can't be felt.
    public const double Worth = 20;
    private const int Most = 6;
    private static readonly Dictionary<string, Stall> Seen = new(StringComparer.Ordinal);

    public static long Begin() => Stopwatch.GetTimestamp();

    public static void End(long began, string part) => Add(part, Stopwatch.GetElapsedTime(began).TotalMilliseconds);

    public static void Add(string part, double ms)
    {
        if (ms < Worth) return;
        lock (Seen) Seen[part] = Seen.TryGetValue(part, out var was) ? new(part, Math.Max(was.Ms, ms), was.Times + 1) : new(part, ms, 1);
    }

    public static List<Stall> Longest()
    {
        lock (Seen) return [.. Seen.Values.OrderByDescending(s => s.Ms).Take(Most)];
    }

    public static string Say(IReadOnlyList<Stall> stalls) => stalls.Count == 0 ? "None longer than a blink." :
        string.Join(", ", stalls.Select(s => $"{s.Part} {s.Ms:0} ms{(s.Times > 1 ? $" ({s.Times} times)" : string.Empty)}")) + ".";

    public static void Clear()
    {
        lock (Seen) Seen.Clear();
    }
}
