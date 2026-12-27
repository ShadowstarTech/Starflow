using System;
using System.Text.RegularExpressions;

namespace Starflow;

// What the name of a shared function says about it. Names look like Plugin.Part.Function, sometimes with a .V2 on the end.
public static class IpcNames
{
    private static readonly Regex Version = new(@"\.V\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] ReadStarts = ["Is", "Has", "Get", "Can", "Are", "Was", "Should", "Current", "Any", "Count", "Num", "List", "ApiVersion", "Version", "Enabled", "Status", "State"];
    private static readonly string[] ReadEnds = ["Enabled", "Running", "Busy", "InProgress", "Progress", "Ready", "Active", "Loaded", "Version", "Versions", "State", "Status", "Count"];
    private static readonly string[] ActStarts =
    [
        "Set", "Start", "Stop", "Toggle", "Enable", "Disable", "Add", "Remove", "Delete", "Run", "Open", "Close", "Execute", "Apply",
        "Reset", "Clear", "Abort", "Enqueue", "Import", "Create", "Move", "Reload", "Pause", "Resume", "Use", "Go", "Teleport", "Register", "Unregister",
    ];

    public static string Prefix(string? name)
    {
        var text = (name ?? string.Empty).Trim();
        var dot = text.IndexOf('.');
        return dot <= 0 ? text : text[..dot];
    }

    // AutoRetainer.PluginState.IsBusy -> IsBusy, Penumbra.GetMods.V5 -> GetMods
    public static string Short(string? name)
    {
        var text = Version.Replace((name ?? string.Empty).Trim(), string.Empty);
        var dot = text.LastIndexOf('.');
        return dot < 0 ? text : text[(dot + 1)..];
    }

    // True when the name says it only answers a question. A card asks these over and over, so anything that
    // might do something when asked is held until the player says it is safe.
    public static bool Reads(string? name)
    {
        var text = Short(name);
        if (text.Length == 0 || Starts(text, ActStarts)) return false;
        return Starts(text, ReadStarts) || Array.Exists(ReadEnds, e => text.EndsWith(e, StringComparison.Ordinal));
    }

    // Named like something to call, so not like something a plugin announces.
    public static bool LooksCalled(string? name) => Starts(Short(name), ActStarts) || Starts(Short(name), ["Is", "Has", "Get", "Can", "Are", "ApiVersion", "Version"]);

    // SetSuppressed pairs with GetSuppressed, IsSuppressed, or Suppressed next to it.
    public static bool Pairs(string setter, string getter)
    {
        var set = Short(setter);
        if (!Starts(set, ["Set"]) || Parent(setter) != Parent(getter)) return false;
        var what = set[3..];
        var get = Short(getter);
        return get == what || get == "Get" + what || get == "Is" + what || get == "Get" + what + "Enabled" || get == "Is" + what + "Enabled";
    }

    private static string Parent(string name)
    {
        var text = Version.Replace(name.Trim(), string.Empty);
        var dot = text.LastIndexOf('.');
        return dot < 0 ? string.Empty : text[..dot];
    }

    // The next letter has to begin a new word, so Island is not Is and Settings is not Set.
    private static bool Starts(string text, string[] words) => Array.Exists(words, w =>
        text.StartsWith(w, StringComparison.Ordinal) && (text.Length == w.Length || !char.IsLower(text[w.Length])));
}
