using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Starflow;

// Pair requests from sync plugins. Off until you allow it in Settings, and only looked at while a flow uses them.
internal static partial class Bridges
{
    // One file for each, in the Sync folder.
    public static readonly SyncLink[] SyncLinks = [new LightlessLink(), new PlayerSyncLink()];

    private static readonly TimeSpan SyncEvery = TimeSpan.FromSeconds(2);
    private static readonly HashSet<string> syncSeen = new(StringComparer.Ordinal);
    private static DateTime syncAt;

    private static bool SyncAllowed => Plugin.Instance.Configuration.SyncLinks;

    // Who is waiting right now, in every sync plugin that is on.
    public static List<SyncAsk> SyncWaiting() => !SyncAllowed ? [] :
        SyncLinks.SelectMany(l => Running(l.Plugin) is { } plugin ? l.Waiting(plugin) : []).Select(a => a with { Name = WithWorld(a.Name) }).ToList();

    public static void FollowSync(Moments moments, DateTime now)
    {
        if (!SyncAllowed || now - syncAt < SyncEvery) return;
        syncAt = now;
        var waiting = SyncWaiting();
        foreach (var ask in waiting)
            if (syncSeen.Add(ask.Plugin + ask.Id)) moments.Add(Moments.Sync, ask.Plugin, ask.Name, now);
        // Someone who asks again later counts again.
        syncSeen.IntersectWith(waiting.Select(a => a.Plugin + a.Id));
    }

    public static ActResult AnswerSync(Card card)
    {
        if (!SyncAllowed) return new ActResult(false, "Turn on Allow Answering Pair Requests in Settings first.");
        var on = SyncLinks.Where(l => FindPlugin(l.Plugin) is { Loaded: true }).ToList();
        if (on.Count == 0) return new ActResult(false, "Lightless Sync and PlayerSync are both off.");
        var fits = SyncAsks.Pick(card, SyncWaiting(), GameWatch.FriendKeys, out var why);
        if (fits.Count == 0) return new ActResult(false, on.Find(l => l.Broken is not null)?.Broken ?? why);
        var yes = card.Option != SyncAsks.Dismiss;
        var done = new List<SyncAsk>();
        foreach (var ask in fits)
        {
            var link = SyncLinks.First(l => l.Key == ask.Plugin);
            if (Running(link.Plugin) is not { } plugin || (yes ? link.Accept(plugin, ask) : link.Dismiss(plugin, ask)) is not { } task) continue;
            // Their server can say no. The look back below tells you.
            _ = task.ContinueWith(t => Plugin.Log.Verbose(t.Exception, "A pair request could not be answered"), TaskContinuationOptions.OnlyOnFaulted);
            done.Add(ask);
        }
        if (done.Count == 0) return new ActResult(false, on.Find(l => l.Broken is not null)?.Broken ?? "The sync plugin isn't ready yet.");
        var names = string.Join(", ", done.Select(a => a.Name.Length == 0 ? "someone without a name" : a.Name));
        return new ActResult(true, $"{(yes ? "Accepted" : "Dismissed")} {names}")
        {
            Look = () => SyncWaiting().Any(w => done.Any(d => d.Plugin == w.Plugin && d.Id == w.Id)) ? "The request is still waiting. Answer it in the sync plugin." : null,
        };
    }

    private static readonly Dictionary<string, (long At, string Say)> syncStates = [];

    // For the card and Settings: what works right now. Looked up every two seconds at most while it is on screen.
    public static string SyncState(SyncLink link)
    {
        var now = Environment.TickCount64;
        if (!syncStates.TryGetValue(link.Key, out var state) || now - state.At > 2000) syncStates[link.Key] = state = (now, SyncStateNow(link));
        return state.Say;
    }

    private static string SyncStateNow(SyncLink link) => FindPlugin(link.Plugin) is not { Loaded: true } ? "off or not installed"
        : link.Broken ?? (Running(link.Plugin) is { } plugin ? link.Waiting(plugin).Count is var count && link.Broken is { } now ? now : $"working, {count} waiting" : "starting");

    // Sync plugins often leave the world out. One player with that name nearby settles it.
    private static string WithWorld(string name)
    {
        var clean = name.Replace(" @ ", "@", StringComparison.Ordinal).Trim();
        if (clean.Length == 0 || clean.Contains('@')) return clean;
        var near = Plugin.ObjectTable.OfType<IPlayerCharacter>().Where(p => p.Name.TextValue == clean).Select(p => p.HomeWorld.ValueNullable?.Name.ExtractText() ?? string.Empty).ToList();
        return near is [{ Length: > 0 } world] ? $"{clean}@{world}" : clean;
    }

    // Another plugin's running instance, from Dalamud's own list.
    private static object? Running(string name)
    {
        if (FindPlugin(name) is not { Loaded: true }) return null;
        try
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var manager = DalamudService("Dalamud.Plugin.Internal.PluginManager");
            if (manager?.GetType().GetProperty("InstalledPlugins", any)?.GetValue(manager) is not IEnumerable all) return null;
            foreach (var one in all)
            {
                var type = one.GetType();
                if (type.GetProperty("InternalName", any)?.GetValue(one) as string != name || type.GetProperty("IsLoaded", any)?.GetValue(one) is not true) continue;
                for (var at = type; at is not null; at = at.BaseType)
                    if (at.GetField("instance", any)?.GetValue(one) is { } instance) return instance;
            }
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Could not reach {Plugin}", name); }
        return null;
    }
}
