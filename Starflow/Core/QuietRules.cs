using System;
using System.Linq;

namespace Starflow;

// Which pause from Settings is holding a flow. A flow that waits for a mode is not held by the pause for that same
// mode: "When GPose" would otherwise sit out all of GPose.
internal static class QuietRules
{
    // The pause's name, or null when nothing holds the flow.
    public static string? Holding(Configuration config, World world, FlowItem flow)
    {
        if (flow.IgnoreQuiet) return null;
        // What the game says during a loading screen is not reliable, so this one holds every flow.
        if (config.QuietBetweenAreas && world.Has("BetweenAreas")) return "Between Areas";
        foreach (var (on, state, name) in Pauses(config))
            if (on && world.Has(state) && !WaitsFor(flow, world, state)) return name;
        return null;
    }

    private static (bool On, string State, string Name)[] Pauses(Configuration config) =>
    [
        (config.QuietInCutscene, "Cutscene", "Cutscene"),
        (config.QuietInGpose, "GPose", "GPose"),
        (config.QuietWhenOccupied, "Occupied", "Occupied"),
        (config.QuietWhenDead, "Dead", "Dead"),
        (config.QuietInCombat, "InCombat", "Combat"),
        (config.QuietInDuty, "InDuty", "Duty"),
        (config.QuietWhenTargeting, "HasTarget", "You Have a Target"),
        (config.QuietWhenTargeted, "Targeted", "A Player Is Targeting You"),
        (config.QuietWhenEmoting, "Emoting", "Emoting"),
        (config.QuietWhenPluginBusy, "PluginBusy", "Another Plugin Is Busy"),
    ];

    private static bool WaitsFor(FlowItem flow, World world, string state) => flow.Active(Section.When).Exists(c =>
        c.Type == CardType.State && !c.Not && Eval.Words(c.Value).Any(v => StateTable.Find(v) is { } mode && world.Has(mode.Key)
            && (mode.Key == state || (state == "Occupied" && mode.Busy))));
}
