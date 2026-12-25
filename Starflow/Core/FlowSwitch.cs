using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Flows and folders that other flows can look at or switch. A flow is written as its Id, a folder as "folder:" and its
// path, and "self" is the flow the card is in. No Dalamud types, so it can be tested.
public static class FlowSwitch
{
    public const string Self = "self";
    private const string FolderHead = "folder:";
    private const string FlowHead = "flow:";

    // Set by the plugin, so a card can say a flow's name.
    public static Func<string, FlowItem?> FlowById { get; set; } = _ => null;

    public static string ForFolder(string path) => FolderHead + Folders.Clean(path);

    // The folder a card points at, or null when it points at a flow.
    public static string? FolderOf(string? target)
    {
        var text = Plain(target);
        return text.StartsWith(FolderHead, StringComparison.OrdinalIgnoreCase) && Folders.Clean(text[FolderHead.Length..]) is { Length: > 0 } path ? path : null;
    }

    // A row ticked in a list starts with =.
    private static string Plain(string? target) => (target ?? string.Empty).Trim().TrimStart('=').Trim();

    // The off folder a flow or folder sits in, or null.
    public static string? RestsIn(IReadOnlyList<string> off, string path) =>
        off.Count == 0 || Folders.Clean(path).Length == 0 ? null : off.FirstOrDefault(f => Folders.Under(path, f));

    public static string Name(string? target)
    {
        var text = Plain(target);
        if (text.Length == 0) return "a Flow";
        if (text == Self) return "This Flow";
        return FolderOf(text) is { } folder ? $"Folder {folder}" : FlowById(text)?.Name ?? "a Missing Flow";
    }

    // Whether a card still points at something. A folder can come and go, so only a flow counts as missing.
    public static bool Known(string? target) => Plain(target) is { Length: > 0 } text && (text == Self || FolderOf(text) is not null || FlowById(text) is not null);

    public static string Slot(string flowId) => FlowHead + flowId;

    // What the card changes, for putting it back. Nothing for the flow's own switch: putting that back would start it again.
    public static string? Slot(Card card)
    {
        var text = Plain(card.Value);
        if (text.Length == 0 || text == Self) return null;
        return FolderOf(text) is { } folder ? FolderHead + folder.ToLowerInvariant() : FlowHead + text;
    }

    public static bool IsSlot(string key) => key.StartsWith(FlowHead, StringComparison.Ordinal) || key.StartsWith(FolderHead, StringComparison.Ordinal);

    // Whether a slot is the switch of the flow itself, or of a folder it sits in.
    public static bool Holds(string key, FlowItem flow) =>
        key == FlowHead + flow.Id || (FolderOf(key) is { } folder && Folders.Under(flow.FolderKey, folder));

    public static string SlotName(string key) => FolderOf(key) is { } folder ? $"folder {folder}" : Name(key[FlowHead.Length..]);

    // The folder's own switch. It can be on inside a folder that is off.
    public static bool FolderOn(IReadOnlyList<string> off, string path) =>
        !off.Any(f => Folders.Clean(f).Equals(Folders.Clean(path), StringComparison.OrdinalIgnoreCase));

    public static bool SetFolder(List<string> off, string path, bool on)
    {
        path = Folders.Clean(path);
        if (path.Length == 0 || FolderOn(off, path) == on) return false;
        if (on) off.RemoveAll(f => Folders.Clean(f).Equals(path, StringComparison.OrdinalIgnoreCase));
        else off.Add(path);
        return true;
    }

    // New ids for flows that are about to join the list. Cards that point at one of them keep pointing at it.
    public static void Renew(IReadOnlyList<FlowItem> flows)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var flow in flows)
        {
            var fresh = Guid.NewGuid().ToString("N");
            ids[flow.Id] = fresh;
            flow.Id = fresh;
            foreach (var card in flow.Cards) card.Id = Guid.NewGuid().ToString("N");
        }
        foreach (var card in flows.SelectMany(f => f.Cards)) Retarget(card, t => ids.GetValueOrDefault(t, t));
    }

    // The flows and folders a card points at, without "self".
    public static IEnumerable<string> Targets(Card card) => card.Type switch
    {
        CardType.FlowSet => Plain(card.Value) is { Length: > 0 } one && one != Self ? [one] : [],
        CardType.FlowState => ValueList.Parts(card.Value).Select(Plain).Where(p => p.Length > 0),
        _ => [],
    };

    public static void Retarget(Card card, Func<string, string> change)
    {
        if (card.Type == CardType.FlowSet && Plain(card.Value) is { Length: > 0 } one && one != Self) card.Value = change(one);
        else if (card.Type == CardType.FlowState) card.Value = string.Join(" | ", ValueList.Parts(card.Value).Select(p => "=" + change(Plain(p))));
    }

    // What a typed name means: a flow by its name, or a folder by its path or its last part. A flow wins. Null when nothing fits.
    public static string? Named(IReadOnlyList<FlowItem> flows, IEnumerable<string> folders, string? typed)
    {
        var name = (typed ?? string.Empty).Trim();
        if (name.Length == 0) return null;
        if (flows.FirstOrDefault(f => f.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) is { } flow) return flow.Id;
        var all = AllFolders(flows, folders);
        var path = Folders.Clean(name);
        return (all.Find(f => f.Equals(path, StringComparison.OrdinalIgnoreCase)) ?? all.Find(f => Folders.Leaf(f).Equals(name, StringComparison.OrdinalIgnoreCase))) is { } folder
            ? ForFolder(folder) : null;
    }

    // ---------- folders ----------

    // Every folder there is, with the ones around it, in order.
    public static List<string> AllFolders(IEnumerable<FlowItem> flows, IEnumerable<string> folders)
    {
        var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in folders.Concat(flows.Select(f => f.FolderKey)))
        {
            for (var p = Folders.Clean(path); p.Length > 0; p = Folders.Parent(p)) set.Add(p);
        }
        return [.. set];
    }

    // Which flows and folders are on, for remembering it per character. Flows are kept by Id, folders by "folder:" and path.
    public static Dictionary<string, bool> Switches(IReadOnlyList<FlowItem> flows, IReadOnlyList<string> folders, IReadOnlyList<string> off)
    {
        var map = flows.ToDictionary(f => f.Id, f => f.Enabled, StringComparer.Ordinal);
        foreach (var folder in AllFolders(flows, folders)) map[ForFolder(folder)] = FolderOn(off, folder);
        return map;
    }

    // Puts them back. Returns how many changed.
    public static int Put(IReadOnlyDictionary<string, bool> saved, IReadOnlyList<FlowItem> flows, IReadOnlyList<string> folders, List<string> off)
    {
        var changed = 0;
        foreach (var (key, now) in Switches(flows, folders, off))
        {
            if (!saved.TryGetValue(key, out var on) || on == now) continue;
            if (FolderOf(key) is { } folder) SetFolder(off, folder, on);
            else flows.First(f => f.Id == key).Enabled = on;
            changed++;
        }
        return changed;
    }


    // Copies of the flows in a folder, for sharing. The folder goes along under a name, without the ones around it.
    public static List<FlowItem> Bundle(IReadOnlyList<FlowItem> flows, string folder, string? name = null)
    {
        folder = Folders.Clean(folder);
        var root = Folders.Clean((name ?? Folders.Leaf(folder)).Replace('/', ' '));
        if (!Share.TryRead(Share.All(flows.Where(f => Folders.Under(f.FolderKey, folder))), out var copies, out _)) return [];
        Shift(copies, [], [], folder, root);
        return copies;
    }

    // Whether everything a card points at is one of these flows, or a folder inside this one.
    public static bool Within(Card card, IReadOnlyCollection<string> ids, string folder) =>
        Targets(card).ToList() is { Count: > 0 } targets
        && targets.TrueForAll(t => FolderOf(t) is { } f ? folder.Length > 0 && Folders.Under(f, folder) : ids.Contains(t));

    // Moves or renames a folder with everything under it, its switch, and the cards that point at it.
    public static bool Repath(List<FlowItem> flows, List<string> folders, List<string> off, string from, string to)
    {
        from = Folders.Clean(from);
        to = Folders.Clean(to);
        if (to.Length == 0 || from.Equals(to, StringComparison.OrdinalIgnoreCase)) return false;
        if (Folders.Under(to, from)) return false; // a folder cannot go inside itself
        Shift(flows, folders, off, from, to);
        if (!folders.Contains(to, StringComparer.OrdinalIgnoreCase)) folders.Add(to);
        return true;
    }

    // Takes a folder away. What was in it moves up a level, and its own switch goes with it.
    public static void Remove(List<FlowItem> flows, List<string> folders, List<string> off, string folder)
    {
        folder = Folders.Clean(folder);
        off.RemoveAll(f => Folders.Clean(f).Equals(folder, StringComparison.OrdinalIgnoreCase));
        folders.RemoveAll(f => Folders.Clean(f).Equals(folder, StringComparison.OrdinalIgnoreCase));
        Shift(flows, folders, off, folder, Folders.Parent(folder));
    }

    private static void Shift(List<FlowItem> flows, List<string> folders, List<string> off, string from, string to)
    {
        string Swap(string path) => Folders.Under(path, from) ? Folders.Clean(to + "/" + Folders.Clean(path)[from.Length..]) : path;
        foreach (var flow in flows)
        {
            if (Folders.Under(flow.FolderKey, from)) flow.Folder = Swap(flow.FolderKey);
            foreach (var card in flow.Cards.Where(c => Targets(c).Any(t => FolderOf(t) is { } f && Folders.Under(f, from))))
                Retarget(card, t => FolderOf(t) is { } f && Swap(f) is { Length: > 0 } moved ? ForFolder(moved) : t);
        }
        foreach (var list in new[] { folders, off })
        {
            var moved = list.Select(Swap).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            list.Clear();
            list.AddRange(moved);
        }
    }
}

// Two flows can set each other off. After a few switches in a short time, the next one is refused.
public sealed class FlipGuard
{
    public const int Most = 8;
    private static readonly TimeSpan Within = TimeSpan.FromSeconds(30);
    private readonly Dictionary<string, Queue<TimeSpan>> seen = new(StringComparer.Ordinal);

    public bool May(string key, TimeSpan now)
    {
        if (!seen.TryGetValue(key, out var times)) seen[key] = times = new Queue<TimeSpan>();
        while (times.Count > 0 && now - times.Peek() > Within) times.Dequeue();
        if (times.Count >= Most) return false;
        times.Enqueue(now);
        return true;
    }

    public void Clear() => seen.Clear();
}
