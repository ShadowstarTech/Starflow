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
        DrawCosts(cfg);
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

    // Which flows take the longest to check. Closed until asked for, since it is only of use when something feels slow.
    private void DrawCosts(Configuration cfg)
    {
        if (!ImGui.CollapsingHeader("What Costs the Most")) return;
        var engine = plugin.Engine;
        var top = engine.Costs.Top(cfg.Flows, 8);
        if (engine.Checks == 0 || top.Count == 0)
        {
            ImGui.TextDisabled("No flow is being checked.");
            return;
        }
        Ui.Wrapped(Ui.Grey, $"One check takes {engine.CheckMs:0.00} ms, every {Math.Max(0.15, cfg.PollSec):0.##} seconds. {engine.Costs.Top(cfg.Flows, int.MaxValue).Sum(c => c.Ms):0.00} ms of that is flows, and the rest is reading the game.");
        foreach (var (flow, ms) in top)
        {
            ImGui.PushID("cost" + flow.Id);
            ImGui.TextUnformatted($"{ms:0.000} ms");
            ImGui.SameLine();
            if (ImGui.SmallButton(flow.Name.Length == 0 ? "Unnamed" : flow.Name)) plugin.OpenFlow(flow.Id);
            if (FlowCosts.Follows(flow) is { Length: > 0 } follows)
            {
                ImGui.SameLine();
                ImGui.TextDisabled("follows " + follows);
            }
            ImGui.PopID();
        }
        Ui.Wrapped(Ui.Grey, "Longest stalls since loading: " + Stalls.Say(Stalls.Longest()));
    }
}
