using System;

namespace Starflow;

// One installed plugin, as Dalamud reports it.
public sealed record PluginInfo(string Name, string InternalName, bool Loaded)
{
    public string Version { get; init; } = string.Empty;
    public bool Outdated { get; init; }
    public bool Banned { get; init; }
    public bool Testing { get; init; }
    public bool Dev { get; init; }
    public bool Custom { get; init; }
    public bool HasMain { get; init; }
    public bool HasConfig { get; init; }

    public bool Is(string name) =>
        InternalName.Equals(name, StringComparison.OrdinalIgnoreCase) || Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    // "on, testing", "off, out of date"
    public string Line()
    {
        var text = Loaded ? "on" : "off";
        if (Banned) text += ", blocked by Dalamud";
        if (Outdated) text += ", out of date";
        if (Testing) text += ", testing";
        if (Dev) text += ", dev";
        return text;
    }
}

// What the Plugin state card can check. The key is the card's Option; blank is "on", which is what older cards mean.
public static class PluginStates
{
    public static readonly string[] Keys = ["", "off", "installed", "missing", "outdated", "blocked", "testing", "dev"];
    public static readonly string[] Names =
    [
        "On", "Off (Installed, Not Running)", "Installed, On or Off", "Not Installed",
        "Out of Date", "Blocked by Dalamud", "A Testing Version", "A Dev Plugin",
    ];

    public static bool Matches(PluginInfo? plugin, string? option) => (option ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "off" => plugin is { Loaded: false },
        "installed" => plugin is not null,
        "missing" => plugin is null,
        "outdated" => plugin is { Outdated: true },
        "blocked" => plugin is { Banned: true },
        "testing" => plugin is { Testing: true },
        "dev" => plugin is { Dev: true },
        _ => plugin is { Loaded: true },
    };

    public static string Short(string? option) => (option ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "off" => "off",
        "installed" => "installed",
        "missing" => "not installed",
        "outdated" => "out of date",
        "blocked" => "blocked",
        "testing" => "testing",
        "dev" => "dev",
        _ => "on",
    };
}
