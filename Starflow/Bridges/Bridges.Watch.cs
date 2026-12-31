using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Ipc;

namespace Starflow;

// Watch, in the Plugins window: hears everything plugins announce, from Watch to Stop. Nothing here runs the rest of the time.
internal static partial class Bridges
{
    public static readonly WatchLog Watched = new();
    private static readonly List<IDisposable> watchEars = [];
    private static Dictionary<string, string> barBefore = [];
    private static HashSet<string> windowsBefore = [];
    private static long watchAt;

    public static bool Watching { get; private set; }
    // Events with values Starflow can't tell. They are not heard.
    public static int Unheard { get; private set; }

    public static void StartWatching()
    {
        StopWatching();
        Refresh();
        Watched.Clear();
        ReadShapes();
        HearAll();
        barBefore = InfoBarNow();
        windowsBefore = [];
        watchAt = 0;
        Watching = true;
        ScreenWatch.Listen(ScreenWatch.Wanted);
    }

    public static void StopWatching()
    {
        Watching = false;
        foreach (var ear in watchEars) ear.Dispose();
        watchEars.Clear();
        ScreenWatch.Listen(ScreenWatch.Wanted);
    }

    private static void HearAll()
    {
        foreach (var ear in watchEars) ear.Dispose();
        watchEars.Clear();
        Unheard = 0;
        foreach (var entry in Shared.All().Where(e => e.Kind == IpcKind.Event))
        {
            // Some plugins announce each time they draw a frame, for others to draw into.
            if (entry.Name.EndsWith("Draw", StringComparison.Ordinal)) continue;
            if (!entry.Listenable) { Unheard++; continue; }
            var owner = OwnerOf(entry)?.Name ?? IpcNames.Prefix(entry.Name);
            try
            {
                if (Shared.Listen(entry, pieces => Watched.Add(WatchSource.Event, owner, entry.Name, Array.ConvertAll(pieces, Clip), DateTime.Now)) is { } ear) watchEars.Add(ear);
            }
            catch (Exception ex) { Plugin.Log.Verbose(ex, "Could not listen to {Event}", entry.Name); }
        }
    }

    // Four times a second while watching: the info bar and open windows only show as a difference.
    public static void WatchTick(bool pluginsChanged)
    {
        if (!Watching) return;
        if (pluginsChanged) HearAll();
        var tick = Environment.TickCount64;
        if (tick - watchAt < 250) return;
        watchAt = tick;
        var now = DateTime.Now;
        var bar = InfoBarNow();
        foreach (var (name, text) in bar)
            if (barBefore.GetValueOrDefault(name) != text) Watched.Add(WatchSource.InfoBar, name, name, [Clip(text)], now);
        barBefore = bar;
        if (!PluginWindows.Known) return;
        var open = PluginWindows.Open().ToHashSet(StringComparer.Ordinal);
        foreach (var name in windowsBefore.Count == 0 ? [] : open.Except(windowsBefore)) Watched.Add(WatchSource.Window, string.Empty, name, ["opened"], now);
        foreach (var name in windowsBefore.Except(open)) Watched.Add(WatchSource.Window, string.Empty, name, ["closed"], now);
        windowsBefore = open;
    }

    private static string Clip(string text) => text.Length > 300 ? text[..300] + "..." : text;

    // ---------- the info bar ----------

    // Every entry that shows, by its name.
    public static Dictionary<string, string> InfoBarNow()
    {
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var entry in Plugin.DtrBar.Entries)
                if (entry.Shown && !entry.UserHidden) all[entry.Title] = entry.Text?.TextValue.Trim() ?? string.Empty;
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "The info bar could not be read"); }
        return all;
    }

    public static string? InfoBarText(string name) => InfoBarNow().TryGetValue(name.Trim(), out var text) ? text : null;

    private static readonly AnswerWatch changes = new();

    public static double? AnswerChanged(Card card, string answer) => changes.Ago($"{card.Type}|{card.Value}|{card.Extra}|{card.Part}", answer, Environment.TickCount64);

    // ---------- your look ----------

    private static ICallGateSubscriber<nint, int, object>? lookNews;

    // Glamourer says when it is done changing someone.
    public static void HearLooks(bool on)
    {
        if (on == lookNews is not null) return;
        if (on)
        {
            lookNews = Plugin.PluginInterface.GetIpcSubscriber<nint, int, object>("Penumbra.StateFinalized");
            lookNews.Subscribe(OnLook);
            return;
        }
        lookNews!.Unsubscribe(OnLook);
        lookNews = null;
    }

    private static void OnLook(nint who, int kind)
    {
        var what = kind switch { 1 => "design", >= 2 and <= 6 => "revert", 9 => "gear", _ => null };
        if (what is not null && who == (Plugin.ObjectTable.LocalPlayer?.Address ?? 0)) GameWatch.Moments.Add(Moments.Look, what, string.Empty, DateTime.UtcNow);
    }
}
