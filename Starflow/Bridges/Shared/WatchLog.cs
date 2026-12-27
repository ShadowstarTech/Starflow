using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

public enum WatchSource { Event, InfoBar, Chat, Screen, Window }

// One thing Watch noticed. Name is the event, the info bar entry, or the window. Times counts the same thing in a row.
public sealed record WatchLine(DateTime At, WatchSource Source, string Plugin, string Name, string[] Pieces, int Times = 1);

// What Watch has noticed since you pressed it, newest last. In memory only. No Dalamud types, so it can be tested.
public sealed class WatchLog
{
    public const int Max = 300;
    // One that says more than this in five seconds is left out, so it doesn't drown the rest.
    public const int LoudAt = 25;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(5);

    private readonly List<WatchLine> lines = [];
    private readonly Dictionary<string, (DateTime From, int Count)> pace = new(StringComparer.Ordinal);
    private readonly HashSet<string> loud = new(StringComparer.Ordinal);
    private readonly object gate = new();

    // Goes up with each change, so a window knows when to look again.
    public int Serial { get; private set; }

    public void Add(WatchSource source, string plugin, string name, string[] pieces, DateTime now)
    {
        var key = source + "|" + name;
        lock (gate)
        {
            if (loud.Contains(key)) return;
            var (from, count) = pace.GetValueOrDefault(key);
            pace[key] = now - from > Window ? (now, 1) : (from, count + 1);
            if (count + 1 > LoudAt && now - from <= Window)
            {
                loud.Add(key);
                lines.RemoveAll(l => l.Source == source && l.Name == name);
                Serial++;
                return;
            }
            if (lines.Count > 0 && lines[^1] is { } last && last.Source == source && last.Name == name && last.Pieces.SequenceEqual(pieces)) lines[^1] = last with { At = now, Times = last.Times + 1 };
            else lines.Add(new WatchLine(now, source, plugin, name, pieces));
            if (lines.Count > Max) lines.RemoveAt(0);
            Serial++;
        }
    }

    public List<WatchLine> Lines()
    {
        lock (gate) return [.. lines];
    }

    public List<string> Loud()
    {
        lock (gate) return [.. loud.Select(l => l.Split('|', 2)[1])];
    }

    public void Clear()
    {
        lock (gate)
        {
            lines.Clear();
            pace.Clear();
            loud.Clear();
            Serial++;
        }
    }

    // The card that catches the next one like it.
    public static Card Make(WatchLine line, Section section)
    {
        var card = Catalog.Make(section, line.Source switch
        {
            WatchSource.Event => CardType.PluginEvent,
            WatchSource.InfoBar => CardType.InfoBar,
            WatchSource.Chat => CardType.Chat,
            WatchSource.Screen => CardType.OnScreen,
            _ => CardType.PluginWindow,
        });
        var text = line.Pieces.Length > 0 ? line.Pieces[0] : string.Empty;
        switch (line.Source)
        {
            case WatchSource.Event: card.Value = line.Name; break;
            case WatchSource.InfoBar: (card.Value, card.Option) = (line.Name, "=" + text); break;
            case WatchSource.Chat: (card.Option, card.Value) = (ChatPlugin, text); break;
            case WatchSource.Screen: (card.Option, card.Value) = (line.Name, text); break;
            default: card.Value = PluginWindowNames.Stable(line.Name); break;
        }
        return card;
    }

    // The Chat Message channel for what plugins print.
    public const string ChatPlugin = "plugin";
}
