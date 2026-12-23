using System;
using System.Linq;

namespace Starflow;

// Starflow's slash commands. They all do the same thing.
public static class OwnCommands
{
    public static readonly string[] Names = ["/starflow", "/flow", "/fl"];

    // Cards don't send these, so a flow can't set itself off.
    public static bool Is(string? command)
    {
        var head = (command ?? string.Empty).Trim().Split(' ', 2)[0];
        return Names.Contains(head, StringComparer.OrdinalIgnoreCase);
    }
}
