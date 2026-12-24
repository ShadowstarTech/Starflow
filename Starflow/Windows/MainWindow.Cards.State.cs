using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The State card's list: a search box, then every state under its heading. The ones that are true now are green.
public sealed partial class MainWindow
{
    private string stateSearch = string.Empty;

    private void EditState(Configuration cfg, Card card)
    {
        var world = plugin.Engine.Last;
        if (ImGui.BeginCombo("State", StateTable.Label(card.Value), ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.IsWindowAppearing())
            {
                stateSearch = string.Empty;
                ImGui.SetKeyboardFocusHere();
            }
            ImGui.SetNextItemWidth(220);
            ImGui.InputTextWithHint("##stateSearch", "Search: photo, housing, bard...", ref stateSearch, 40);
            var shown = StateTable.Search(stateSearch);
            if (shown.Count == 0) ImGui.TextDisabled("Nothing matches. Try a shorter word.");
            foreach (var group in StateTable.Groups)
            {
                var rows = shown.Where(s => s.Group == group).ToList();
                if (rows.Count == 0) continue;
                Heading(group);
                foreach (var row in rows)
                {
                    var now = world.Known && world.Has(row.Key);
                    if (now) ImGui.PushStyleColor(ImGuiCol.Text, Green);
                    var picked = ImGui.Selectable($"{row.Label}##{row.Key}", row.Key == StateTable.Find(card.Value)?.Key);
                    if (now) ImGui.PopStyleColor();
                    Tip(now ? row.Hint + "\nTrue right now." : row.Hint);
                    if (!picked) continue;
                    card.Value = row.Key;
                    cfg.Save();
                }
            }
            ImGui.EndCombo();
        }
        if (StateTable.Find(card.Value) is not { } info) return;
        ImGui.TextDisabled(info.Hint);
        if (card.Section == Section.When && Array.IndexOf(LoggedOut.States, info.Key) >= 0)
            Ui.Wrapped(Ui.Grey, "Plugin, game setting, banner, sound, speech, and webhook cards work here. The rest wait for a character, so put them in a flow of their own.");
    }
}
