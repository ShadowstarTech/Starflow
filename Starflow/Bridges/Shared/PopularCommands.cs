using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Ready-made commands for plugins many players have, each from the plugin's own help. NAME is for you to fill in.
// Back is the command that undoes it, with the same name filled in.
public static class PopularCommands
{
    public const string Blank = "NAME";

    public sealed record Pick(string Label, string Plugin, string Command, string Back = "");

    public static readonly Pick[] All =
    [
        new("DelvUI: Hide the HUD", "DelvUI", "/delvui hide", "/delvui show"),
        new("DelvUI: Show the HUD", "DelvUI", "/delvui show", "/delvui hide"),
        new("DelvUI: Switch Profile", "DelvUI", "/delvui profile NAME", "/delvui profile NAME"),
        new("Orchestrion: Random Song", "orchestrion", "/porch random", "/porch stop"),
        new("Orchestrion: Stop", "orchestrion", "/porch stop"),
        new("Pet Nicknames: Name Your Minion", "PetRenamer", "/petname set minion \"NAME\"", "/petname clear minion"),
        new("Simple Heels: Raise Yourself a Little", "SimpleHeels", "/heels temp set up 0.1", "/heels temp reset"),
        new("Simple Heels: Turn Off", "SimpleHeels", "/heels disable", "/heels enable"),
        new("Simple Tweaks: Turn a Tweak On", "SimpleTweaksPlugin", "/tweaks enable NAME", "/tweaks disable NAME"),
        new("Simple Tweaks: Turn a Tweak Off", "SimpleTweaksPlugin", "/tweaks disable NAME", "/tweaks enable NAME"),
        new("Splatoon: Turn a Layout On", "Splatoon", "/splatoon enable NAME", "/splatoon disable NAME"),
        new("Splatoon: Turn a Layout Off", "Splatoon", "/splatoon disable NAME", "/splatoon enable NAME"),
        new("Text to Talk: Mute", "TextToTalk", "/disabletts", "/enabletts"),
        new("Text to Talk: Unmute", "TextToTalk", "/enabletts", "/disabletts"),
        new("Text to Talk: Stop Talking Now", "TextToTalk", "/canceltts"),
        new("Text to Talk: Switch Preset", "TextToTalk", "/tttpreset NAME", "/tttpreset NAME"),
        new("Umbra: Switch Toolbar Profile", "Umbra", "/umbra-toolbar-profile NAME", "/umbra-toolbar-profile NAME"),
        new("Umbra: Show an Extra Toolbar", "Umbra", "/umbra-aux show NAME", "/umbra-aux hide NAME"),
        new("Umbra: Hide an Extra Toolbar", "Umbra", "/umbra-aux hide NAME", "/umbra-aux show NAME"),
    ];

    public static List<Pick> Find(Func<string, bool> loaded) => [.. All.Where(p => loaded(p.Plugin))];

    // Which one a command came from, and what stands where NAME was.
    public static (Pick Pick, string Name)? Of(string? command)
    {
        var text = (command ?? string.Empty).Trim();
        foreach (var pick in All)
        {
            var at = pick.Command.IndexOf(Blank, StringComparison.Ordinal);
            if (at < 0)
            {
                if (text.Equals(pick.Command, StringComparison.OrdinalIgnoreCase)) return (pick, string.Empty);
                continue;
            }
            var (head, tail) = (pick.Command[..at], pick.Command[(at + Blank.Length)..]);
            if (text.Length > head.Length + tail.Length && text.StartsWith(head, StringComparison.OrdinalIgnoreCase) && text.EndsWith(tail, StringComparison.Ordinal))
                return (pick, text[head.Length..^tail.Length]);
        }
        return null;
    }

    public static bool Unfilled(string? command) => Of(command) is { Name: Blank };

    // The command that puts it back. Switching to something else can't know what was there, so NAME stays for you to fill in.
    public static string? BackFor(string? command)
    {
        if (Of(command) is not { } found || found.Pick.Back.Length == 0) return null;
        return found.Pick.Back == found.Pick.Command ? found.Pick.Back : found.Pick.Back.Replace(Blank, found.Name, StringComparison.Ordinal);
    }
}
