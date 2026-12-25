using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Card editor: flows that look at other flows, and switch them.
public sealed partial class MainWindow
{
    private bool EditFlowCard(Configuration cfg, FlowItem flow, Card card)
    {
        switch (card.Type)
        {
            case CardType.FlowState: EditFlowState(cfg, flow, card); return true;
            case CardType.FlowSet: EditFlowSet(cfg, flow, card); return true;
            default: return false;
        }
    }

    // Folders first, then every flow but the one the card is in.
    private static List<ListItem> FlowRows(Configuration cfg, FlowItem but) =>
    [
        .. AllFolders(cfg).Select(f => new ListItem(FlowSwitch.ForFolder(f), f, "Folders", "Every flow in this folder.")),
        .. cfg.Flows.Where(f => f.Id != but.Id).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(f => new ListItem(f.Id, f.Name, f.FolderKey.Length == 0 ? "Top Level" : f.FolderKey, f.Notes.Trim())),
    ];

    private void EditFlowState(Configuration cfg, FlowItem flow, Card card)
    {
        var ready = card.Option == "ready" ? 1 : 0;
        string[] ways = ["Is Running", "Is Switched On"];
        ImGui.SetNextItemWidth(160);
        if (Ui.Combo("When It", ref ready, ways, ways.Length)) { card.Option = ready == 1 ? "ready" : string.Empty; cfg.Save(); }
        Ui.Tip("Running: its When is true and it has started. Switched on: its On is ticked, and so is its folder.");
        var last = plugin.Engine.Last;
        EditList(cfg, card, new ListSpec("Flows", FlowRows(cfg, flow), "Search your flows")
        {
            Exact = true,
            CanAll = true,
            Name = FlowSwitch.Name,
            Now = i => last.FlowState?.Invoke(i.Key) is { } state && (card.Option == "ready" ? state.On : state.Running),
            Blank = "Pick a flow or a folder. A folder counts as running while any flow in it runs.",
            Empty = "There are no other flows yet.",
            Open = true,
        });
    }

    private void EditFlowSet(Configuration cfg, FlowItem flow, Card card)
    {
        var rows = FlowRows(cfg, flow);
        // Pasted into the flow it was pointing at, it means this one.
        if (card.Value == flow.Id) { card.Value = FlowSwitch.Self; cfg.Save(); }
        var self = card.Value == FlowSwitch.Self;
        if (self && card.Flag) { card.Flag = false; cfg.Save(); }

        if (!self)
        {
            var on = card.Flag ? 0 : 1;
            string[] ways = ["Turn On", "Turn Off"];
            ImGui.SetNextItemWidth(160);
            if (Ui.Combo("##way", ref on, ways, ways.Length)) { card.Flag = on == 0; cfg.Save(); }
        }
        ImGui.TextWrapped(self ? "Turns this flow off, so it runs only once." : card.Value.Length == 0 ? "Pick a flow or a folder." : FlowSwitch.Name(card.Value));

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##flowFind", "Search your flows", ref flowFind, 40);
        var height = Math.Min(260, (rows.Count + 4) * ImGui.GetTextLineHeightWithSpacing());
        if (ImGui.BeginChild("flowRows", new System.Numerics.Vector2(-1, height), true))
        {
            if (flowFind.Trim().Length == 0 && ImGui.Selectable("This Flow (Run It Once, Then Off)", self)) { card.Value = FlowSwitch.Self; card.Flag = false; cfg.Save(); }
            foreach (var group in ValueList.Search(rows, flowFind).GroupBy(r => r.Group))
            {
                ImGui.TextColored(Ui.Grey, group.Key.ToUpperInvariant());
                foreach (var row in group)
                {
                    if (ImGui.Selectable($"{row.Label}##{row.Key}", card.Value == row.Key)) { card.Value = row.Key; cfg.Save(); }
                    if (row.Hint.Length > 0) Tip(row.Hint);
                }
            }
        }
        ImGui.EndChild();

        if (self) ImGui.TextDisabled("Tick On again when you want it back.");
        else if (FlowSwitch.Slot(card) is { } key && FlowSwitch.Holds(key, flow)) Ui.Wrapped(Amber, "This flow is in that folder, so it stops too. The folder stays off until you switch it back on.");
        else ImGui.TextDisabled(card.Flag ? "It still waits for its own When before it runs." : "It stops, runs its After, and puts its settings back.");
        var blocked = cfg.Flows.Find(f => f.Id != flow.Id && Catalog.Fights(f) && FlowSwitch.Targets(card).Any(t => t == f.Id || (FlowSwitch.FolderOf(t) is { } folder && Folders.Under(f.FolderKey, folder))));
        if (blocked is not null) Ui.Wrapped(Amber, $"{blocked.Name} uses an action or a macro. Only you can switch that one, so this card won't work.");
    }

    private string flowFind = string.Empty;
}
