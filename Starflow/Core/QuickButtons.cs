using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One button on the Quick Buttons bar: a flow or a folder, and what a click does.
public sealed class QuickButton
{
    public string Target { get; set; } = string.Empty;
    public string Act { get; set; } = QuickButtons.Switch;
}

// The flows and folders picked for the bar. No Dalamud types, so it can be tested.
public static class QuickButtons
{
    public const string Switch = "switch";
    public const string Run = "run";
    public const string Try = "try";
    public static readonly (string Key, string Label)[] Acts = [(Switch, "Switch On or Off"), (Run, "Run Once"), (Try, "Try It for a Minute")];

    public static QuickButton? Find(IEnumerable<QuickButton> all, string target) => all.FirstOrDefault(q => q.Target == target);

    // A second pick of the same act takes the button away again.
    public static void Set(List<QuickButton> all, string target, string act)
    {
        // A folder can only be switched.
        if (FlowSwitch.FolderOf(target) is not null) act = Switch;
        if (Find(all, target) is not { } have) all.Add(new QuickButton { Target = target, Act = act });
        else if (have.Act == act) all.Remove(have);
        else have.Act = act;
    }

    public static void Move(List<QuickButton> all, QuickButton button, int by)
    {
        var at = all.IndexOf(button);
        if (at < 0 || at + by < 0 || at + by >= all.Count) return;
        (all[at], all[at + by]) = (all[at + by], all[at]);
    }

    // What can be shown now. A deleted flow keeps its place, so bringing it back brings the button back.
    public static List<QuickButton> Shown(IEnumerable<QuickButton> all, IReadOnlyCollection<string> folders) =>
        [.. all.Where(q => FlowSwitch.FolderOf(q.Target) is { } folder
            ? folders.Contains(folder, StringComparer.OrdinalIgnoreCase)
            : FlowSwitch.FlowById(q.Target) is not null)];

    // Folders that were renamed or moved.
    public static void Repath(List<QuickButton> all, string from, string to)
    {
        foreach (var button in all)
        {
            if (FlowSwitch.FolderOf(button.Target) is not { } folder || !Folders.Under(folder, from)) continue;
            var path = Folders.Clean(to + folder[Folders.Clean(from).Length..]);
            button.Target = path.Length == 0 ? string.Empty : FlowSwitch.ForFolder(path);
        }
        all.RemoveAll(q => q.Target.Length == 0);
    }
}
