using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace Starflow.Windows;

// Editor for the Temporary Moodle card.
public sealed partial class MainWindow
{
    private static readonly Vector2 MoodleIcon = new(24, 32);
    private const int IconsShown = 240;
    private string designName = string.Empty;

    private void EditMadeMoodle(Configuration cfg, Card card, World here)
    {
        var look = MadeMoodles.Read(card);
        void Set(MoodleLook now) { look = now; card.Extra = MadeMoodles.Pack(now); cfg.Save(); }

        DesignRow(cfg, card);
        foreach (var icon in look.Icons.ToList())
        {
            if (Picture(icon, "on" + icon)) Set(look with { Icons = look.Icons.Where(i => i != icon).ToList() });
            Ui.Tip("Click to take it out.");
            ImGui.SameLine();
        }
        Picker(look.Icons.Count == 0 ? "Pick an Icon..." : "+ Icon...", "moodleIcon", 420, search =>
        {
            var shown = 0;
            var wide = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + 4) / (MoodleIcon.X + 12)));
            foreach (var row in GameData.StatusIcons)
            {
                if (!Hit(search, row.Name)) continue;
                if (shown == IconsShown) { ImGui.TextDisabled("Search to see more."); break; }
                if (shown++ % wide != 0) ImGui.SameLine();
                var on = look.Icons.Contains(row.Icon);
                if (on) ImGui.PushStyleColor(ImGuiCol.Button, Ui.Green);
                if (Picture(row.Icon, "pick" + row.Icon)) Set(look with { Icons = on ? look.Icons.Where(i => i != row.Icon).ToList() : [.. look.Icons, row.Icon] });
                if (on) ImGui.PopStyleColor();
                Ui.Tip(row.Name);
            }
            return false;
        });
        ImGui.TextDisabled(look.Icons.Count > 1 ? $"One of these {look.Icons.Count} icons each time." : "Pick more than one icon to get a random one each time.");

        EditText(cfg, card, "Title", "Battery {battery}%");
        if (Many(card)) ImGui.TextDisabled($"A line can have its own description: Title {MadeMoodles.Split} Description");
        var about = card.Option;
        ImGui.TextUnformatted("Description");
        if (Ui.Paragraph("##about", "What it says when you point at it. Values such as {zone} work here too.", ref about, 1000, new Vector2(-1, 60))) { card.Option = about; cfg.Save(); }
        TokenHint(Said(card) + card.Option, here);
        ImGui.TextDisabled("For color: [color=red]text[/color], [glow=blue]text[/glow], and [i]text[/i].");

        var type = look.Type;
        ImGui.SetNextItemWidth(160);
        if (Ui.Combo("Kind", ref type, MadeMoodles.Types, MadeMoodles.Types.Length)) Set(look with { Type = type });
        var most = look.Icons.Count == 0 ? 1 : look.Icons.Max(i => GameData.StatusIcons.FirstOrDefault(s => s.Icon == i)?.Stacks ?? 1);
        if (most > 1 || look.Stacks > 1)
        {
            var stacks = look.Stacks;
            if (ImGui.SliderInt("Stacks", ref stacks, 1, Math.Clamp(most, 2, MadeMoodles.StacksMax))) Set(look with { Stacks = Math.Clamp(stacks, 1, MadeMoodles.StacksMax) });
        }
        var timed = look.Seconds > 0;
        if (ImGui.Checkbox("Show a Timer", ref timed)) Set(look with { Seconds = timed ? 1800 : 0 });
        if (timed)
        {
            ImGui.SameLine();
            var minutes = look.Seconds / 60d;
            ImGui.SetNextItemWidth(130);
            if (ImGui.InputDouble("##timer", ref minutes, 1, 10, "%.1f min")) Set(look with { Seconds = (int)Math.Clamp(minutes * 60, 1, MadeMoodles.LongestDays * 86400d) });
        }
        else Ui.Tip("Off, it stays until the flow stops.");
        Pick(cfg, look.Effect.Length == 0 ? "Effect: None" : "Effect: " + look.Effect, ["None", .. GameData.StatusEffects], v => Set(look with { Effect = v == "None" ? string.Empty : v }));
        Ui.Tip("What plays on you when it goes on.");
        var click = look.ClickOff;
        if (ImGui.Checkbox("I Can Right-Click It Off", ref click)) Set(look with { ClickOff = click });
        Flag(cfg, card, "Keep the Words Up to Date", "Values in the text follow along while the flow is on.", "The text stays as it was when the flow started.");
        ImGui.TextWrapped("It isn't added to your Moodles list, and comes off when the flow stops. Players who sync with you may see it too.");
        MoodlesNote();
    }

    // Designs you kept, one of your Moodles to start from, and a copy for Moodles.
    private void DesignRow(Configuration cfg, Card card)
    {
        var kept = cfg.Lists.Where(l => l.Kind == MadeMoodles.Kind).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (ImGui.Button("Designs...")) { designName = string.Empty; ImGui.OpenPopup("designs"); }
        Ui.Tip("Keep this design for other flows, or start from one you have.");
        if (!ImGui.BeginPopup("designs")) return;
        PickMoodle(cfg, "design", Bridges.AllMoodles, m => { if (Bridges.DesignOf(m.Id) is { } mine) MadeMoodles.Put(card, mine); });
        Ui.Tip("Copies one of your own Moodles to this card. The one in Moodles stays as it is.");
        foreach (var design in kept)
        {
            if (ImGui.Selectable($"{design.Name}##{design.Id}", false, ImGuiSelectableFlags.None, new Vector2(220, 0)) && MadeMoodles.Load(design.Values.FirstOrDefault()) is { } look)
            {
                MadeMoodles.Put(card, look);
                cfg.Save();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (!ImGui.SmallButton($"Delete##{design.Id}")) continue;
            cfg.Lists.Remove(design);
            cfg.Save();
        }
        ImGui.Separator();
        ImGui.SetNextItemWidth(220);
        ImGui.InputTextWithHint("##designName", "Name this design", ref designName, SavedLists.NameMax);
        ImGui.SameLine();
        ImGui.BeginDisabled(designName.Trim().Length == 0 || MadeMoodles.Gap(card) is not null);
        if (ImGui.Button("Keep"))
        {
            cfg.Lists.Add(new SavedList { Name = SavedLists.Free(cfg.Lists, MadeMoodles.Kind, designName), Kind = MadeMoodles.Kind, Values = [MadeMoodles.Save(card)] });
            designName = string.Empty;
            cfg.Save();
        }
        ImGui.EndDisabled();
        if (ImGui.Button("Copy for Moodles")) ImGui.SetClipboardText(MadeMoodles.ForMoodles(MadeMoodles.Read(card), Guid.NewGuid()));
        Ui.Tip("To keep it in Moodles as well: open its Moodles tab and press the import button. Values in {braces} stay as written.");
        ImGui.EndPopup();
    }

    private static bool Picture(int icon, string id)
    {
        ImGui.PushID(id);
        var clicked = ImGui.ImageButton(Plugin.Textures.GetFromGameIcon(new GameIconLookup((uint)icon)).GetWrapOrEmpty().Handle, MoodleIcon);
        ImGui.PopID();
        return clicked;
    }
}
