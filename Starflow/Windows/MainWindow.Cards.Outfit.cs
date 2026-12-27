using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the Glamour Item and Show or Hide Gear cards.
public sealed partial class MainWindow
{
    private void EditGlamourItem(Configuration cfg, Card card)
    {
        var place = Outfit.Place(card);
        // An item for one place doesn't fit another. Dyes do.
        Choice(cfg, "Where", Outfit.PlaceKeys, Outfit.PlaceNames, v =>
        {
            if (v == place.Key) return;
            card.Option = v;
            card.Value = string.Empty;
            RandomPick.Off(card);
        }, place.Key);
        var kind = Outfit.Kind(card);
        Choice(cfg, "Do", Outfit.Kinds, Outfit.KindNames, v => { card.Extra = v; if (v != Outfit.Item) { card.Value = string.Empty; RandomPick.Off(card); } }, kind);
        place = Outfit.Place(card);

        if (kind == Outfit.Item)
        {
            var glasses = place.Key == Outfit.Glasses;
            EditList(cfg, card, new ListSpec("Items", GameData.CarriedGear(place.Key), glasses ? "Search glasses" : "Search what you carry, or any item")
            {
                Exact = true, More = glasses ? null : () => GameData.GearFor(place.Key), Name = v => Outfit.Label(place.Key, v),
                Blank = "Tick an item, or search for one.", Empty = "Nothing you carry goes there. Search for one.",
            });
            ImGui.TextDisabled(RandomPick.On(card) ? "One of them each time the flow starts." : "Tick more than one to get a random one each time.");
        }
        if (kind is Outfit.Item or Outfit.Dye && place.Key != Outfit.Glasses)
        {
            var (one, two) = Outfit.Dyes(card);
            DyePick(cfg, "First Dye", one, v => card.Detail = Outfit.PackDyes(v, two));
            DyePick(cfg, "Second Dye", two, v => card.Detail = Outfit.PackDyes(one, v));
        }
        else if (kind == Outfit.Dye) ImGui.TextColored(Amber, "Glasses can't be dyed.");
        Flag(cfg, card, "Keep It On When My Gear Changes", "It stays until the flow stops.", "Changing that piece of gear or your job takes it off.");
        if (place.Key is "main" or "off") ImGui.TextWrapped("Weapons only show when they are the kind your job uses.");
        ImGui.TextDisabled("Goes on top of a Glamourer Design. What was there comes back when the flow stops.");
    }

    private void EditGlamourShow(Configuration cfg, Card card)
    {
        var part = Outfit.Parts[Outfit.Part(card)];
        Choice(cfg, "What", Outfit.PartKeys, Outfit.PartNames, v => card.Option = v, part.Key);
        part = Outfit.Parts[Outfit.Part(card)];
        string[] ways = part.Key == "visor" ? ["Down", "Up"] : ["Show", "Hide"];
        Choice(cfg, "Do", ["on", "off"], ways, v => card.Flag = v == "on", card.Flag ? "on" : "off");
        ImGui.TextDisabled("It goes back to how it was when the flow stops.");
    }

    // A dye by name, with its color.
    private void DyePick(Configuration cfg, string label, string now, Action<string> set)
    {
        var known = GameData.Dyes.FirstOrDefault(d => d.Key == now);
        if (known is not null) { ImGui.ColorButton("##" + label, new Vector4(known.Color, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(ImGui.GetFrameHeight())); ImGui.SameLine(); }
        if (ImGui.Button($"{label}: {Outfit.DyeName(now)}###{label}")) { findText = string.Empty; ImGui.OpenPopup("dye:" + label); }
        if (!ImGui.BeginPopup("dye:" + label)) return;
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(280);
        ImGui.InputTextWithHint("##find", "Search dyes", ref findText, 40);
        ImGui.BeginChild("scroll", new Vector2(280, 320));
        foreach (var key in new[] { string.Empty, "0", Outfit.AnyDye }) Row(key, Outfit.DyeName(key), null);
        var shade = -1;
        foreach (var dye in GameData.Dyes)
        {
            if (shade != dye.Shade && findText.Length == 0) ImGui.Separator();
            shade = dye.Shade;
            Row(dye.Key, dye.Name, dye.Color);
        }
        ImGui.EndChild();
        ImGui.EndPopup();

        void Row(string key, string name, Vector3? color)
        {
            if (findText.Length > 0 && !name.Contains(findText.Trim(), StringComparison.OrdinalIgnoreCase)) return;
            if (color is { } c) { ImGui.ColorButton("##c" + key, new Vector4(c, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(ImGui.GetTextLineHeight())); ImGui.SameLine(); }
            if (!ImGui.Selectable($"{name}##dye{key}", key == now)) return;
            set(key);
            cfg.Save();
            ImGui.CloseCurrentPopup();
        }
    }
}
