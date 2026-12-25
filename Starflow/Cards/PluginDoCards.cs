using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// Do: turning other plugins on and off, and using what they share.
internal static class PluginDoCards
{
    private const string Group = "Plugins";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Collection, "Plugin Collection", "Turn a plugin collection on or off", Group) with
        {
            OnceToo = _ => true,
            NoCharacter = _ => true,
            Find = "enable disable",
            Gap = c => NeedsValue(c, "collection name"),
            Chip = c => $"{OnOff(c)} Collection {Or(c.Value, "name")}",
            Slotted = _ => true,
            Yours = c => Blank(c.Value) ? null : "collection",
        },
        CardInfo.Do(CardType.PluginSet, "Plugin On or Off", "Turn one plugin on or off", Group) with
        {
            OnceToo = _ => true,
            NoCharacter = _ => true,
            Find = "saved temporary enable disable",
            Gap = c => NeedsValue(c, "plugin name"),
            Chip = c => $"{OnOff(c)} Plugin {Or(c.Value, "name")}{(c.Permanent ? string.Empty : " (Temp)")}",
            Needs = c => c.Value,
            Slotted = _ => true,
        },
        CardInfo.Do(CardType.PluginControl, "Plugin Control", "YesAlready, Pandora's Box, open a window", Group) with
        {
            NoCharacter = _ => true,
            Find = "switches settings",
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
        CardInfo.Do(CardType.PluginCall, "Plugin Function", "Use something a plugin shares", Group) with
        {
            NoCharacter = _ => true,
            Find = "set start function ipc",
            Lasts = true,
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
            "yesalready-pause" => "YesAlready Pause " + Timing.Say(Seconds(c, 10)),
            "pandora-feature" => $"Pandora {Or(c.Value, "feature")} {state}",
            "open-main" => $"Open {Or(c.Value, "a Plugin")}",
            "open-config" => $"Open {(Blank(c.Value) ? "a Plugin's" : c.Value.Trim())} Settings",
            _ => "Plugin Control",
        };
    }
}
