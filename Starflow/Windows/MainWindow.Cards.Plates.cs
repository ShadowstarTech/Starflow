using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace Starflow.Windows;

// Editors for the nameplate cards.
public sealed partial class MainWindow
{
    private void EditPlateLine(Configuration cfg, Card card, World here)
    {
        EditText(cfg, card, "Text", "Dancing at {zone}");
        PlateColors(cfg, card.Extra, v => card.Extra = v);
        ImGui.TextWrapped("Only you see it, on a line of its own above your name. For something other players can see, use Custom Title with Honorific, or a Temporary Moodle.");
        TokenHint(Said(card), here);
    }

    private void EditPlateMark(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Who", PlateCards.WhoKeys, PlateCards.WhoNames, v => card.Option = v, PlateCards.Who(card));
        if (PlateCards.Who(card) == PlateCards.Named) EditPeople(cfg, card, here, "Who", "Nobody picked yet.", whole: true, more: Group("Friends", GameWatch.FriendNames), current: here.TargetName, none: "Nobody");
        PlateColors(cfg, card.Detail, v => card.Detail = v);
        var icon = GameData.PlateIcons.FirstOrDefault(i => i.Icon == card.Number);
        if (icon.Icon != 0) { ImGui.Image(Plugin.Textures.GetFromGameIcon(new GameIconLookup(icon.Icon)).GetWrapOrEmpty().Handle, new Vector2(ImGui.GetFrameHeight())); ImGui.SameLine(); }
        Picker(icon.Icon == 0 ? "Icon: As It Is" : "Icon: " + icon.Name, "plateIcon", 300, search =>
        {
            if (ImGui.Selectable("As It Is")) { card.Number = 0; cfg.Save(); return true; }
            foreach (var (id, name) in GameData.PlateIcons)
            {
                if (!Hit(search, name)) continue;
                ImGui.Image(Plugin.Textures.GetFromGameIcon(new GameIconLookup(id)).GetWrapOrEmpty().Handle, new Vector2(ImGui.GetTextLineHeight()));
                ImGui.SameLine();
                if (!ImGui.Selectable($"{name}##{id}", id == card.Number)) continue;
                card.Number = (int)id;
                cfg.Save();
                return true;
            }
            return false;
        });
        Text(cfg, "Note", v => card.Value = v, card.Value, "Regular, sent you a tell", PlateCards.TextMax);
        ImGui.TextWrapped("On your screen only, on the nameplate of that player. It comes off when the flow stops. Highlights don't show in PvP.");
        TokenHint(card.Value, here);
    }

    private void EditPlatePart(Configuration cfg, Card card)
    {
        Choice(cfg, "Do", PlateCards.PartKeys, PlateCards.PartNames, v => card.Option = v, PlateCards.Part(card));
        if (PlateCards.Part(card) == PlateCards.ColorName) PlateColors(cfg, card.Detail, v => card.Detail = v);
        ImGui.TextDisabled("On your screen only. It goes back when the flow stops.");
    }

    private static void PlateColors(Configuration cfg, string now, Action<string> set)
    {
        var (color, glow) = Titles.Colors(now);
        color = Color(cfg, "Color", color, new Vector3(1, 0.85f, 0.4f), c => set(Titles.Pack(c, glow)));
        Color(cfg, "Glow", glow, new Vector3(0.35f, 0.75f, 0.7f), c => set(Titles.Pack(color, c)));
    }
}
