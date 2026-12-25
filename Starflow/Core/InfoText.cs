using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// What the server info bar says. One flow by name when it is short, or how many are on.
public static class InfoText
{
    private const int Longest = 24;
    private const int Most = 15;

    public static (string Text, string Tip) For(IReadOnlyList<string> names, string how)
    {
        if (names.Count == 0) return ("Flows: 0", "No flow is on.\n" + how);
        var text = names.Count == 1 && names[0].Length <= Longest ? "Flow: " + names[0] : $"Flows: {names.Count}";
        var more = names.Count > Most ? $"\nand {names.Count - Most} more" : string.Empty;
        return (text, "On now:\n" + string.Join("\n", names.Take(Most)) + more + "\n\n" + how);
    }
}
