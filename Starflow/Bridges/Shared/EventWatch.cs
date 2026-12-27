using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Pieces is each value on its own. Text is all of them.
public sealed record PluginHeard(double AgeSec, string Text, params string[] Pieces);

// Listens to the plugin events that flows use, and nothing else. Remembers the last time each one fired.
public sealed class EventWatch(IpcBook book) : IDisposable
{
    private readonly Dictionary<string, (IDisposable Stop, string Signature)> ears = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long At, string[] Pieces)> last = new(StringComparer.Ordinal);
    private readonly object gate = new();

    // Called with every event name flows ask for, when that changes. False when one of them can't be heard yet.
    public bool Sync(IEnumerable<string> names)
    {
        var want = names.Select(n => n.Trim()).Where(n => n.Length > 0).ToHashSet(StringComparer.Ordinal);
        foreach (var name in ears.Keys.ToList())
        {
            // Stop when no flow asks, or when others now listen with another shape: a wrong shape would trip the sender.
            var others = book.Find(name, true);
            if (want.Contains(name) && (others is null || others.Signature == ears[name].Signature)) continue;
            ears[name].Stop.Dispose();
            ears.Remove(name);
        }
        foreach (var name in want)
        {
            if (ears.ContainsKey(name) || book.Find(name, true) is not { Listenable: true } entry) continue;
            try
            {
                if (book.Listen(entry, pieces => Hear(name, pieces)) is { } stop) ears[name] = (stop, entry.Signature);
            }
            catch (Exception) { /* tried again on the next pass */ }
        }
        return want.All(ears.ContainsKey);
    }

    public bool Listening(string? name) => ears.ContainsKey((name ?? string.Empty).Trim());

    public PluginHeard? Last(string? name)
    {
        lock (gate)
        {
            return last.TryGetValue((name ?? string.Empty).Trim(), out var hit)
                ? new PluginHeard((Environment.TickCount64 - hit.At) / 1000.0, string.Join(" | ", hit.Pieces), hit.Pieces)
                : null;
        }
    }

    // Plugins may announce from any thread.
    private void Hear(string name, string[] pieces)
    {
        var said = Array.ConvertAll(pieces, p => p.Length > 1000 ? p[..1000] : p);
        lock (gate) last[name] = (Environment.TickCount64, said);
    }

    public void Dispose()
    {
        foreach (var ear in ears.Values) ear.Stop.Dispose();
        ears.Clear();
    }
}
