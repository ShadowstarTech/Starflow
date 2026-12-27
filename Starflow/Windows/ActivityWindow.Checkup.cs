using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The Checkup tab: what is wrong with your flows, if anything.
public sealed partial class ActivityWindow
{
    private List<Trouble> troubles = [];
    private long lookedAt = long.MinValue;

    private void DrawCheckup()
    {
        var cfg = plugin.Configuration;
        // Every two seconds is plenty while you look at it.
        if (Environment.TickCount64 - lookedAt > 2000)
        {
            lookedAt = Environment.TickCount64;
            troubles = Checkup.Look(cfg.Flows, name => Bridges.FindPlugin(name)?.Loaded, plugin.Engine.Error);
        }
        var on = cfg.Flows.Count(f => f.Enabled);
        ImGui.TextDisabled($"Goes through the flows that are switched on. {on} of {cfg.Flows.Count} are.");
        ImGui.Separator();
        if (troubles.Count == 0)
        {
            ImGui.TextDisabled(on == 0 ? "No flow is switched on." : "Nothing wrong that Starflow can see.");
            return;
        }
        foreach (var flow in troubles.Select(t => t.Flow).Distinct())
        {
            ImGui.PushID(flow.Id);
            ImGui.TextUnformatted(flow.Name);
            ImGui.SameLine();
            if (ImGui.SmallButton("Open")) plugin.OpenFlow(flow.Id);
            foreach (var trouble in troubles.Where(t => t.Flow == flow)) Ui.Wrapped(trouble.Bad ? Ui.Amber : Ui.Grey, "  " + trouble.Say.TrimEnd('.') + ".");
            ImGui.PopID();
        }
    }
}
