using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// Do: turning other plugins on and off, and using what they share.
internal static class PluginDoCards
{
    private const string Group = "Plugins";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Collection, "Plugin Collection", "Enable or disable a collection", Group) with
        {
            Gap = c => NeedsValue(c, "collection name"),
            Chip = c => $"{OnOff(c)} Collection {Or(c.Value, "name")}",
            Yours = c => Blank(c.Value) ? null : "collection",
        },
        CardInfo.Do(CardType.PluginSet, "Plugin On or Off", "One plugin, saved or temporary", Group) with
        {
            Gap = c => NeedsValue(c, "plugin name"),
            Chip = c => $"{OnOff(c)} Plugin {Or(c.Value, "name")}{(c.Permanent ? string.Empty : " (Temp)")}",
            Needs = c => c.Value,
        },
        CardInfo.Do(CardType.PluginControl, "Plugin Control", "YesAlready and Pandora's Box switches, or open a plugin's window", Group) with
        {
            Start = c => { c.Option = "yesalready"; c.Flag = false; c.Number = 10; },
            Gap = ControlGap,
            Chip = Control,
            Needs = c => c.Option switch
            {
                "open-main" or "open-config" => c.Value,
                "pandora-feature" => "PandorasBox",
                _ => "YesAlready",
            },
            // A pause or an opened window has nothing to put back.
            Slotted = c => c.Option is "yesalready" or "yesalready-feature" or "pandora-feature",
        },
        CardInfo.Do(CardType.PluginCall, "Plugin Function", "Set or start something in a plugin, through what it shares", Group) with
        {
            Gap = c => NeedsValue(c, "plugin function"),
            Chip = c => $"{Share(c.Value, "Plugin Function")}{Args(c.Extra)}",
            Needs = c => IpcNames.Prefix(c.Value),
            // Only with a way to read the old value back.
            Slotted = c => !Blank(c.Option),
            Typed = TypedText.Extra,
        },
    ];

    private static string OnOff(Card c) => c.Flag ? "Enable" : "Disable";

    private static string? ControlGap(Card c)
    {
        if (Blank(c.Option)) return "what to control";
        if (!Blank(c.Value)) return null;
        return c.Option switch
        {
            "pandora-feature" or "yesalready-feature" => "feature name",
            "open-main" or "open-config" => "plugin name",
            _ => null,
        };
    }

    private static string Control(Card c)
    {
        var state = c.Flag ? "On" : "Off";
        return c.Option switch
        {
            "yesalready" => $"YesAlready {state}",
            "yesalready-feature" => $"YesAlready {Or(c.Value, "feature")} {state}",
            "yesalready-pause" => $"YesAlready Pause {Seconds(c, 10)} s",
            "pandora-feature" => $"Pandora {Or(c.Value, "feature")} {state}",
            "open-main" => $"Open {Or(c.Value, "a Plugin")}",
            "open-config" => $"Open {(Blank(c.Value) ? "a Plugin's" : c.Value.Trim())} Settings",
            _ => "Plugin Control",
        };
    }
}
