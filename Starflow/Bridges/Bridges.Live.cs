using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Starflow;

// Values inside a running plugin. Looked at only while a flow that is on, a panel, or an open list uses one.
internal static partial class Bridges
{
    // What one plugin held when it was last read, and which of those are new since the time before.
    public sealed record LiveList(string Plugin, IReadOnlyList<KeyValuePair<string, string>> Values, IReadOnlySet<string> Changed, bool Again);

    private static readonly Dictionary<string, (string? Text, long At)> live = new(StringComparer.OrdinalIgnoreCase);
    private static volatile LiveList? liveList;
    private static volatile bool liveReading;

    public static LiveList? LiveOf(PluginInfo plugin) => liveList is { } list && list.Plugin == plugin.InternalName ? list : null;
    public static bool LiveReading => liveReading;
    public static void ForgetLive() => liveList = null;

    // One value, read at most once a second. Null when the plugin is off or has no such value now.
    public static string? LiveText(string? plugin, string? path)
    {
        var key = (plugin ?? string.Empty).Trim() + "\n" + (path ?? string.Empty).Trim();
        var now = Environment.TickCount64;
        if (live.TryGetValue(key, out var hit) && now - hit.At < 1000) return hit.Text;
        if (live.Count > 300) live.Clear();
        string? text = null;
        try { if (FindPlugin(plugin) is { Loaded: true } info && Running(info.InternalName) is { } running) text = LiveValues.Read(running, path); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Could not read a live value"); }
        live[key] = (text, now);
        return text;
    }

    // Reads all of one plugin's values in the background. Only when you ask.
    public static void ReadLive(PluginInfo plugin)
    {
        if (liveReading || Running(plugin.InternalName) is not { } running) return;
        liveReading = true;
        var before = LiveOf(plugin)?.Values;
        var name = plugin.InternalName;
        Task.Run(() =>
        {
            try
            {
                var values = LiveValues.List(running);
                var had = before?.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
                var changed = had is null ? [] : values.Where(p => !had.TryGetValue(p.Key, out var was) || was != p.Value).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                liveList = new LiveList(name, values, changed, had is not null);
            }
            catch (Exception ex)
            {
                Plugin.Log.Verbose(ex, "Could not list live values");
                liveList = new LiveList(name, [], new HashSet<string>(), false);
            }
            finally { liveReading = false; }
        });
    }

    // For {ask:Plugin.Function}. A name in a token has no capitals to go by.
    public static string? AskedText(string name, string part)
    {
        var entry = Shared.All().FirstOrDefault(e => e.Kind == IpcKind.Function && e.Args.Length == 0 && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        return entry is not null && Ask(entry.Name, string.Empty, part) is { Ok: true } answer ? answer.Text : null;
    }

    // The pieces of an answer, for picking one. Asks once.
    public static List<KeyValuePair<string, string>> PartsOf(Card card)
    {
        var parts = new List<KeyValuePair<string, string>>();
        if (Shared.Find(card.Value) is not { Kind: IpcKind.Function } entry || !MayAsk(entry)) return parts;
        Shared.Invoke(entry, PluginValue.SplitArgs(card.Extra, entry.Args.Length), value => { parts = AnswerParts.Of(value); return string.Empty; }, out _, out _);
        return parts;
    }

    // Another plugin's running instance, from Dalamud's own list. Don't keep it: that would hold the plugin in memory.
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
