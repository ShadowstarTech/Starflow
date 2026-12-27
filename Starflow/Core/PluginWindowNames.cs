using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Names of plugin windows, as the plugins write them: "Title##id" or "Title 1.2###id". No Dalamud types, so it can be tested.
public static class PluginWindowNames
{
    private const string Fixed = "###";

    public static string Title(string name) => name.Split("##", 2)[0].Trim();

    // What a card keeps. The part after ### stays the same when the title counts or shows a version.
    public static string Stable(string name)
    {
        var at = name.IndexOf(Fixed, StringComparison.Ordinal);
        return at >= 0 ? name[at..] : Title(name) is { Length: > 0 } title ? title : name;
    }

    // For the card. "###AutoRetainer" reads AutoRetainer.
    public static string Shown(string value) => value.TrimStart('#');

    public static bool Open(IReadOnlyList<string> open, string value) => Eval.Words(value).Any(want =>
        want.StartsWith(Fixed, StringComparison.Ordinal) ? open.Any(n => n.EndsWith(want, StringComparison.Ordinal))
            : open.Any(n => Title(n).Contains(want, StringComparison.OrdinalIgnoreCase)));
}
