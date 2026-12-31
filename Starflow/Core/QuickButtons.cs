using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One thing on the Quick Buttons bar: a flow or a folder and what a click does, a command, or a line of text.
public sealed class QuickButton
{
    public string Target { get; set; } = string.Empty;
    public string Act { get; set; } = QuickButtons.Switch;
    // What a command or a line is called. Flows and folders have their own names.
    public string Name { get; set; } = string.Empty;
}

// The flows and folders picked for the bar. No Dalamud types, so it can be tested.
public static class QuickButtons
{
    public const string Switch = "switch";
    public const string Run = "run";
    public const string Try = "try";
    // Target is the command, or the text with its {tokens}.
    public const string Command = "command";
    public const string Line = "line";
    public const int NameMax = 40, TextMax = 240, LinesMax = 30;

    public static bool Free(QuickButton button) => button.Act is Command or Line;

    // False when it is already there, or there is no room.
    public static bool AddLine(List<QuickButton> all, string name, string text)
    {
        if (all.Count(q => q.Act == Line) >= LinesMax || all.Exists(q => q.Act == Line && q.Target == text)) return false;
        all.Add(new QuickButton { Act = Line, Name = name.Length > NameMax ? name[..NameMax] : name, Target = text });
        return true;
    }

    // Why a command can't go on a button, or null when it can.
    public static string? Problem(QuickButton button) =>
        string.IsNullOrWhiteSpace(button.Target) ? button.Act == Line ? "Type what to show." : "Type a command."
        : button.Act != Command ? null
        : !button.Target.TrimStart().StartsWith('/') ? "A command starts with a slash."
        : Tokens.HeadIsToken(button.Target) ? "The command word has to be typed, not a token." : null;
    public static readonly (string Key, string Label)[] Acts = [(Switch, "Switch On or Off"), (Run, "Run Once"), (Try, "Try It for a Minute")];

    public static QuickButton? Find(IEnumerable<QuickButton> all, string target) => all.FirstOrDefault(q => !Free(q) && q.Target == target);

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
        [.. all.Where(q => Free(q) ? Problem(q) is null : FlowSwitch.FolderOf(q.Target) is { } folder
            ? folders.Contains(folder, StringComparer.OrdinalIgnoreCase)
            : FlowSwitch.FlowById(q.Target) is not null)];

    // Folders that were renamed or moved.
    public static void Repath(List<QuickButton> all, string from, string to)
    {
        foreach (var button in all)
        {
            if (Free(button) || FlowSwitch.FolderOf(button.Target) is not { } folder || !Folders.Under(folder, from)) continue;
            var path = Folders.Clean(to + folder[Folders.Clean(from).Length..]);
            button.Target = path.Length == 0 ? string.Empty : FlowSwitch.ForFolder(path);
        }
        all.RemoveAll(q => q.Target.Length == 0);
    }
}
