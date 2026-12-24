using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The Game Window card's list: a search box, then every window under its heading. The open ones are green.
public sealed partial class MainWindow
{
    private string windowSearch = string.Empty;

    private void EditGameWindow(Configuration cfg, Card card, World here)
    {
        var chosen = Eval.Words(card.Value);
        if (ImGui.BeginCombo("Windows", chosen.Length == 0 ? "Pick one or more" : string.Join(", ", chosen), ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.IsWindowAppearing())
            {
                windowSearch = string.Empty;
                ImGui.SetKeyboardFocusHere();
            }
            ImGui.SetNextItemWidth(220);
            ImGui.InputTextWithHint("##windowSearch", "Search: bag, map, pf...", ref windowSearch, 40);
            var shown = WindowTable.Search(windowSearch);
            if (shown.Count == 0) ImGui.TextDisabled("Not listed. Open it in game, then use Open Now below.");
            if (windowSearch.Trim().Length == 0) Row(WindowTable.Any, "Any window with a title bar, such as Inventory or Map.");
            foreach (var group in WindowTable.Groups)
            {
                var rows = shown.Where(w => w.Group == group).ToList();
                if (rows.Count == 0) continue;
                Heading(group);
                foreach (var row in rows) Row(row.Label, string.Empty);
            }
            ImGui.EndCombo();
        }
        Pick(cfg, "Open Now", WindowTable.OpenNow(here.Windows), v => card.Value = AddWord(card.Value, v));
        ImGui.TextDisabled("With more than one, any of them counts.");
        ImGui.TextWrapped("To do something when it closes, put that in After. For while it's closed, right-click the card and pick Set to Not.");
        if (chosen.Contains("Party Finder", StringComparer.OrdinalIgnoreCase))
            ImGui.TextWrapped("This is the window only. For when you have a listing up, use the State card and pick Party Finder Listing Up.");

        void Row(string label, string tip)
        {
            var on = chosen.Contains(label, StringComparer.OrdinalIgnoreCase);
            var open = WindowTable.Open(here.Windows, label);
            if (open) ImGui.PushStyleColor(ImGuiCol.Text, Green);
            var clicked = ImGui.Selectable($"{label}##win{label}", on, ImGuiSelectableFlags.DontClosePopups);
            if (open) ImGui.PopStyleColor();
            if (tip.Length > 0) Tip(tip);
            if (!clicked) return;
            card.Value = on ? string.Join("|", chosen.Where(w => !w.Equals(label, StringComparison.OrdinalIgnoreCase))) : AddWord(card.Value, label);
            cfg.Save();
        }
    }
}
