using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The + Add list: a search box, recently used cards, then every card under its group heading.
public sealed partial class MainWindow
{
    private const int RecentMax = 6;
    private string addSearch = string.Empty;

    private void DrawAddList(Configuration cfg, FlowItem flow, Section section, bool condition)
    {
        ImGui.TextDisabled(condition ? "Conditions. The same list serves When and Until." : "Actions. The same list serves Do and After.");
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(460);
        var enter = ImGui.InputTextWithHint("##addSearch", "Search: party, chat, glamour, travel...", ref addSearch, 40, ImGuiInputTextFlags.EnterReturnsTrue);

        var hits = Catalog.Search(section, addSearch);
        // A search also finds single states, such as GPose, and adds the State card already set to it.
        var states = condition && addSearch.Trim().Length > 0 ? StateTable.Search(addSearch) : [];
        if (enter && hits.Count == 0 && states.Count > 0)
        {
            AddState(cfg, flow, section, states[0]);
            return;
        }
        if (enter && hits.Count > 0)
        {
            AddCard(cfg, flow, section, hits[0].Type);
            ImGui.CloseCurrentPopup();
            return;
        }

        var popular = condition && addSearch.Trim().Length > 0 ? PopularPicks.Find(addSearch, IsShared) : [];
        var rowHeight = ImGui.GetTextLineHeightWithSpacing();
        ImGui.BeginChild("addList", new Vector2(460, System.Math.Min(420, (hits.Count + states.Count + popular.Count + 8) * rowHeight)), false);
        if (addSearch.Trim().Length > 0)
        {
            if (hits.Count + states.Count + popular.Count == 0) ImGui.TextDisabled("Nothing matches. Try a shorter word.");
            foreach (var desc in hits) AddRow(cfg, flow, section, desc, true);
            foreach (var state in states)
            {
                if (ImGui.Selectable($"{state.Label}##state{state.Key}")) AddState(cfg, flow, section, state);
                Tip(state.Hint);
                ImGui.SameLine(260);
                ImGui.TextDisabled("State, ready to go");
            }
            foreach (var pick in popular)
            {
                if (ImGui.Selectable($"{pick.Label}##{pick.Function}"))
                {
                    PopularPicks.Use(AddCard(cfg, flow, section, CardType.PluginRead), pick);
                    cfg.Save();
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine(260);
                ImGui.TextDisabled("Plugin Status, ready to go");
            }
            if (hits.Count + states.Count > 0) ImGui.TextDisabled("Enter adds the first one.");
        }
        else
        {
            var recent = cfg.RecentCards
                .Select(type => hits.FirstOrDefault(d => d.Type == type))
                .Where(d => d is not null)
                .Take(RecentMax)
                .ToList();
            if (recent.Count > 0)
            {
                Heading("Recent");
                foreach (var desc in recent) AddRow(cfg, flow, section, desc!, false, "recent");
            }
            foreach (var group in Catalog.Headings(section))
            {
                var inGroup = hits.Where(d => d.Group == group).ToList();
                if (inGroup.Count == 0) continue;
                Heading(group);
                foreach (var desc in inGroup) AddRow(cfg, flow, section, desc, false);
            }
        }
        ImGui.EndChild();
    }

    private void AddState(Configuration cfg, FlowItem flow, Section section, StateInfo state)
    {
        AddCard(cfg, flow, section, CardType.State).Value = state.Key;
        cfg.Save();
        ImGui.CloseCurrentPopup();
    }

    private static void Heading(string text)
    {
        ImGui.Spacing();
        ImGui.TextColored(Ui.Grey, text.ToUpperInvariant());
        ImGui.Separator();
    }

    private void AddRow(Configuration cfg, FlowItem flow, Section section, CardInfo desc, bool showGroup, string idSuffix = "")
    {
        if (ImGui.Selectable($"{desc.Label}##{desc.Type}{idSuffix}"))
        {
            AddCard(cfg, flow, section, desc.Type);
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine(170);
        ImGui.TextDisabled(showGroup && desc.Group.Length > 0 ? $"{desc.Hint}  ·  {desc.Group}" : desc.Hint);
    }

    private Card AddCard(Configuration cfg, FlowItem flow, Section section, string type)
    {
        var card = Catalog.Make(section, type);
        flow.Cards.Add(card);
        selectedCard = card.Id;
        side = Side.Card;
        cfg.RecentCards.Remove(type);
        cfg.RecentCards.Insert(0, type);
        if (cfg.RecentCards.Count > 12) cfg.RecentCards.RemoveRange(12, cfg.RecentCards.Count - 12);
        cfg.Save();
        return card;
    }
}
