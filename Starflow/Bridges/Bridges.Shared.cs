using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Dalamud.Plugin;

namespace Starflow;

// Any plugin: what is installed, what it shares, what it has saved, and what it announces.
internal static partial class Bridges
{
    public sealed record Answer(bool Ok, string Text, string Error, long At);

    public static readonly IpcBook Shared = new(Registry, Subscriber, ShapeOf);
    public static readonly PluginSettings Settings = new(() => Plugin.PluginInterface.ConfigFile.DirectoryName);
    public static readonly EventWatch Events = new(Shared);

    private static List<PluginInfo> pluginList = [];
    private static bool listKnown;
    private static volatile bool moved;
    private static long movedAt = long.MinValue;
    // Worked out once per plugin list, because the windows ask on every frame.
    private static readonly Dictionary<string, PluginInfo?> owners = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, List<(string Command, string Help)>> commands = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Answer> answers = new(StringComparer.Ordinal);
    private static object? registry;
    private static bool registryFailed;

    // Dalamud said a plugin turned on or off. Can come from any thread.
    public static void PluginsMoved() => moved = true;

    // True once after a change, and once more a moment later: a plugin can finish sharing its functions after it says it is on.
    public static bool PluginsChanged()
    {
        if (moved)
        {
            moved = false;
            movedAt = Environment.TickCount64;
            Refresh();
            return true;
        }
        if (movedAt == long.MinValue || Environment.TickCount64 - movedAt < 3000) return false;
        movedAt = long.MinValue;
        Refresh();
        return true;
    }

    // Reads the plugin list and what plugins share again, the next time something asks.
    public static void Refresh()
    {
        listKnown = false;
        Shared.Refresh();
        answers.Clear();
        live.Clear();
    }

    // Every installed plugin, on or off, by name. Kept until one turns on or off, or you press Refresh.
    public static IReadOnlyList<PluginInfo> Plugins()
    {
        if (listKnown) return pluginList;
        listKnown = true;
        owners.Clear();
        commands.Clear();
        try
        {
            pluginList = Plugin.PluginInterface.InstalledPlugins
                .Where(p => !string.IsNullOrWhiteSpace(p.InternalName))
                .Select(p => new PluginInfo(p.Name, p.InternalName, p.IsLoaded)
                {
                    Version = p.Version?.ToString() ?? string.Empty,
                    Outdated = p.IsOutdated,
                    Banned = p.IsBanned,
                    Testing = p.IsTesting,
                    Dev = p.IsDev,
                    Custom = p.IsThirdParty,
                    HasMain = p.HasMainUi,
                    HasConfig = p.HasConfigUi,
                })
                // A dev copy and an installed copy share a name. The one that is running speaks for it.
                .GroupBy(p => p.InternalName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(p => p.Loaded).First())
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Plugin list failed");
        }
        return pluginList;
    }

    public static PluginInfo? FindPlugin(string? name)
    {
        var text = (name ?? string.Empty).Trim();
        return text.Length == 0 ? null : Plugins().FirstOrDefault(p => p.Is(text));
    }

    // The installed plugin behind a shared function, or null when its name gives no match.
    public static PluginInfo? OwnerOf(IpcEntry entry)
    {
        Plugins();
        var key = entry.Name + "\n" + entry.Kind;
        if (owners.TryGetValue(key, out var known)) return known;
        return owners[key] = entry.Owners.Select(FindPlugin).FirstOrDefault(p => p is not null);
    }

    public static IEnumerable<IpcEntry> SharedBy(PluginInfo plugin) => Shared.All().Where(e => OwnerOf(e) == plugin);

    // Slash commands a plugin registered.
    public static IReadOnlyList<(string Command, string Help)> CommandsOf(PluginInfo plugin)
    {
        Plugins();
        if (commands.TryGetValue(plugin.InternalName, out var known)) return known;
        var list = new List<(string Command, string Help)>();
        foreach (var (command, info) in Plugin.CommandManager.Commands)
        {
            var assembly = info.Handler?.Method.Module.Assembly;
            if (assembly is null) continue;
            var owner = AssemblyLoadContext.GetLoadContext(assembly)?.Name ?? string.Empty;
            if (plugin.Is(owner) || plugin.Is(assembly.GetName().Name ?? string.Empty)) list.Add((command, info.HelpMessage ?? string.Empty));
        }
        list.Sort((a, b) => string.Compare(a.Command, b.Command, StringComparison.OrdinalIgnoreCase));
        return commands[plugin.InternalName] = list;
    }

    public static bool OpenWindow(string plugin, bool settings, out string detail)
    {
        try
        {
            var found = Plugin.PluginInterface.InstalledPlugins.FirstOrDefault(p => p.IsLoaded
                && (p.InternalName.Equals(plugin, StringComparison.OrdinalIgnoreCase) || p.Name.Equals(plugin, StringComparison.OrdinalIgnoreCase)));
            detail = found is null ? $"{plugin} is not loaded."
                : !(settings ? found.HasConfigUi : found.HasMainUi) ? $"{plugin} has no {(settings ? "settings" : "main")} window to open."
                : string.Empty;
            if (detail.Length > 0) return false;
            if (settings) found!.OpenConfigUi(); else found!.OpenMainUi();
            detail = $"Opened {found.Name}{(settings ? " settings" : string.Empty)}";
            return true;
        }
        catch (Exception ex)
        {
            detail = $"{plugin}: {ex.Message}";
            return false;
        }
    }

    // ---------- reading ----------

    // Safe to ask over and over: the name says it only answers, or the player said so.
    public static bool MayAsk(IpcEntry entry) => entry.Reads || Plugin.Instance.Configuration.TrustedReads.Contains(entry.Name);

    // Asks a shared function, at most once a second for each question. Lists and other big answers every 5 seconds,
    // and a plugin that throws is left alone for 5 seconds.
    public static Answer Ask(string? name, string? extra, string? part = null)
    {
        var key = (name ?? string.Empty).Trim() + "\n" + extra + "\n\n" + part;
        var now = Environment.TickCount64;
        var entry = Shared.Find(name);
        if (answers.TryGetValue(key, out var hit))
        {
            var simple = hit.Ok && entry?.Returns is { Typeable: true };
            if (now - hit.At < (simple ? 1000 : hit.Ok || entry is not null ? 5000 : 500)) return hit;
        }
        if (answers.Count > 500) answers.Clear();
        return answers[key] = AskNow(entry, name, extra, part, now);
    }

    // Drops the kept answers, so the next look asks again.
    public static void Forget() => answers.Clear();

    private static Answer AskNow(IpcEntry? entry, string? name, string? extra, string? part, long now)
    {
        if (entry is null) return new Answer(false, string.Empty, NotShared(name), now);
        if (entry.Kind != IpcKind.Function) return new Answer(false, string.Empty, "This one does something and gives no answer. Use it in Do.", now);
        if (!MayAsk(entry)) return new Answer(false, string.Empty, "Held: its name doesn't say it only reads. Tick the box below if it does.", now);
        return Shared.Invoke(entry, PluginValue.SplitArgs(extra, entry.Args.Length), value => AnswerParts.One(value, part), out var text, out var error)
            ? new Answer(true, text, string.Empty, now)
            : new Answer(false, string.Empty, error, now);
    }

    public static string NotShared(string? name)
    {
        if (!Shared.Available) return "Dalamud's list of shared functions can't be read in this version.";
        var plugin = IpcNames.Prefix(name);
        return FindPlugin(plugin) switch
        {
            null => $"{name} isn't shared right now. Is {plugin} installed?",
            { Loaded: false } => $"{plugin} is off.",
            _ => $"{plugin} is on but isn't sharing {IpcNames.Short(name)}.",
        };
    }

    // The Plugin Status, Plugin Setting, and Live Value cards.
    public static string? CardAnswer(Card card)
    {
        if (card.Type == CardType.PluginSetting) return Settings.Read(card.Value, card.Extra);
        if (card.Type == CardType.PluginLive) return LiveText(card.Value, card.Extra);
        var answer = Ask(card.Value, card.Extra, card.Part);
        return answer.Ok ? answer.Text : null;
    }

    // Listens to the events these flows use, and to no others. False when one of them can't be heard yet.
    public static bool SyncEvents(IEnumerable<FlowItem> flows)
    {
        return Events.Sync(flows.SelectMany(f => f.Cards).Where(c => c.Type == CardType.PluginEvent && !c.Off).Select(c => c.Value ?? string.Empty));
    }

    // ---------- calling ----------

    // Runs a Plugin function card. Original is what CallBack needs to undo it, or null when nothing is put back.
    public static bool Call(Card card, Func<string, string> fill, out string? original, out string detail)
    {
        original = null;
        var entry = Shared.Find(card.Value);
        if (entry is null) { detail = NotShared(card.Value); return false; }
        var args = PluginValue.SplitArgs(card.Extra, entry.Args.Length).Select(fill).ToArray();
        string? before = null;
        var getter = string.IsNullOrWhiteSpace(card.Option) ? null : Shared.Find(card.Option);
        if (getter is not null && IpcBook.ReadsBack(entry, getter) && MayAsk(getter)
            && Shared.Invoke(getter, args[..^1], out var was, out _) && !was.Contains('\n')) before = was;
        if (!Shared.Invoke(entry, args, out var answer, out var error))
        {
            detail = $"{IpcNames.Prefix(card.Value)} refused: {error}";
            return false;
        }
        // The reading cards should see the change now, not at their next turn.
        answers.Clear();
        detail = $"{entry.Short}({string.Join(", ", args)})" + (answer.Length > 0 ? $" said {answer}" : string.Empty);
        if (before is not null) original = PluginValue.JoinArgs([.. args[..^1], before]);
        else if (!string.IsNullOrWhiteSpace(card.Option)) detail += ". The old value couldn't be read, so it won't be put back";
        return true;
    }

    // Puts back what a Plugin function card changed.
    public static bool CallBack(string name, string original, out string error)
    {
        var entry = Shared.Find(name);
        if (entry is null) { error = NotShared(name); return false; }
        answers.Clear();
        return Shared.Invoke(entry, PluginValue.SplitArgs(original, entry.Args.Length), out _, out error);
    }

    // ---------- Dalamud ----------

    // Dalamud's registry of shared functions. It is an internal part, so this is allowed to come back empty.
    private static object? Registry()
    {
        if (registry is not null || registryFailed) return registry;
        try
        {
            registry = DalamudService("Dalamud.Plugin.Ipc.Internal.CallGate");
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Dalamud's list of shared functions could not be read. Cards that use other plugins' functions are off.");
        }
        registryFailed = registry is null;
        return registry;
    }

    // One of Dalamud's internal parts, by its full name. Only for reading what it has no public way to show.
    private static object? DalamudService(string type)
    {
        var dalamud = typeof(IDalamudPluginInterface).Assembly;
        return dalamud.GetType("Dalamud.Service`1", true)!.MakeGenericType(dalamud.GetType(type, true)!)
            .GetMethod("Get", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(null, null);
    }

    private static object? Subscriber(string name, Type[] types)
    {
        var get = typeof(IDalamudPluginInterface).GetMethods().First(m =>
            m.Name == nameof(IDalamudPluginInterface.GetIpcSubscriber) && m.GetGenericArguments().Length == types.Length && m.GetParameters().Length == 1);
        return get.MakeGenericMethod(types).Invoke(Plugin.PluginInterface, [name]);
    }
}
