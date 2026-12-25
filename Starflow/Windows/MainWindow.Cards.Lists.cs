using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Saved lists, and Do cards that pick one of several values at random. Both sit on top of the list box.
public sealed partial class MainWindow
{
    // Ticked, with only one value so far. Nothing to save yet.
    private string randomOpen = string.Empty;
    private string linesCard = string.Empty;
    private string linesText = string.Empty;
    private string listName = string.Empty;
    // What the Test buttons picked last.
    private readonly Dictionary<string, string> tested = new(StringComparer.Ordinal);

    // Every change to a card's list goes through here, so a saved list and its other cards follow.
    private static void PutList(Configuration cfg, Card card, List<string> values, ListField at = ListField.Value)
    {
        SavedLists.Put(card, values, at);
        SavedLists.Changed(cfg.Lists, cfg.Flows, card, at);
        cfg.Save();
    }

    private void SavedListRow(Configuration cfg, Card card, ListField at = ListField.Value)
    {
        var kind = SavedLists.Kind(card, at);
        if (kind.Length == 0) return;
        var lists = cfg.Lists.Where(l => l.Kind == kind).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var used = SavedLists.Find(cfg.Lists, card, at);
        if (lists.Count > 0)
        {
            string[] names = ["None", .. lists.Select(l => l.Name)];
            var index = used is null ? 0 : lists.IndexOf(used) + 1;
            ImGui.SetNextItemWidth(160);
            if (Ui.Combo("Saved List", ref index, names, names.Length))
            {
                if (index == 0) SavedLists.Tie(card, at, string.Empty);
                else SavedLists.Use(card, lists[index - 1], at);
                cfg.Save();
                used = SavedLists.Find(cfg.Lists, card, at);
            }
            Ui.Tip("Uses a list you saved, in place of what is on this card. None keeps what is here, on this card only.");
        }

        var label = used is null ? "Save as List..." : "Edit List...";
        if (used is null && SavedLists.Get(card, at).Count == 0) return;
        if (lists.Count > 0) Ui.Next(Ui.ButtonWidth(label));
        if (ImGui.Button(label))
        {
            listName = used?.Name ?? string.Empty;
            ImGui.OpenPopup("savedList");
        }
        if (used is null) Ui.Tip("Gives these a name, so other cards can use the same list.");
        if (ImGui.BeginPopup("savedList"))
        {
            if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
            ImGui.SetNextItemWidth(220);
            var enter = ImGui.InputTextWithHint("##listName", kind == SavedLists.Players ? "Example: My Regulars" : "Example: Cozy Zones", ref listName, SavedLists.NameMax, ImGuiInputTextFlags.EnterReturnsTrue);
            ImGui.SameLine();
            if ((ImGui.Button(used is null ? "Save" : "Rename") || enter) && listName.Trim().Length > 0)
            {
                if (used is null) SavedLists.Save(cfg.Lists, card, listName, at);
                else used.Name = SavedLists.Free(cfg.Lists, kind, listName, used.Id);
                cfg.Save();
                ImGui.CloseCurrentPopup();
            }
            if (used is not null)
            {
                if (ImGui.Button("Delete List"))
                {
                    SavedLists.Delete(cfg.Lists, cfg.Flows, used.Id);
                    cfg.Save();
                    ImGui.CloseCurrentPopup();
                }
                Ui.Tip("The cards that use it keep what is on them.");
            }
            ImGui.EndPopup();
        }
        if (SavedLists.Find(cfg.Lists, card, at) is not { } now) return;
        var uses = SavedLists.Uses(cfg.Flows, now.Id);
        if (uses > 1) ImGui.TextWrapped($"{uses} cards use this list. A change here reaches all of them.");
    }

    // Stays open while you take values off, until the tick is cleared.
    private bool Many(Card card)
    {
        if (!RandomPick.Can(card)) return false;
        if (card.More.Count > 0 || card.ListId.Length > 0) randomOpen = card.Id;
        return randomOpen == card.Id;
    }

    private void RandomTick(Configuration cfg, Card card)
    {
        var on = Many(card);
        if (ImGui.Checkbox("Pick One at Random", ref on))
        {
            randomOpen = on ? card.Id : string.Empty;
            if (!on)
            {
                RandomPick.Off(card);
                cfg.Save();
            }
        }
        Tip(on ? "Untick to keep only the first one. Undo brings the others back."
            : "Give it several, and each time it uses one of them. With three or more, it won't use the same one twice in a row.");
    }

    // One line of text, or several to pick from.
    private void EditText(Configuration cfg, Card card, string label, string hint)
    {
        if (!Many(card))
        {
            Text(cfg, label, v => card.Value = v, card.Value, hint);
            RandomTick(cfg, card);
            return;
        }
        SavedListRow(cfg, card);
        // The box keeps your blank lines while you type. It is filled again when the card changes some other way, such as Undo.
        var pool = RandomPick.Pool(card);
        if (linesCard != card.Id || !RandomPick.Lines(linesText).SequenceEqual(pool)) (linesCard, linesText) = (card.Id, string.Join('\n', pool));
        ImGui.TextUnformatted(label);
        if (Ui.Paragraph("##lines", $"One on each line. Example: {hint}", ref linesText, 8000, new Vector2(-1, 110)))
        {
            pool = RandomPick.Lines(linesText);
            PutList(cfg, card, pool);
        }
        ImGui.TextDisabled(pool.Count < 2 ? "Put each one on its own line." : $"{pool.Count} to pick from.");
        RandomTick(cfg, card);
    }

    // One you type or pick, or several ticked in the list box. one draws the usual fields.
    private void EditNames(Configuration cfg, Card card, ListSpec spec, Action one)
    {
        if (!Many(card)) one();
        else EditList(cfg, card, spec);
        RandomTick(cfg, card);
    }

    // For the hints and checks under a card: everything it could say.
    private static string Said(Card card) => string.Join('\n', RandomPick.Pool(card));

    private Card Test(Card card) => RandomPick.Choose(card, tested, Random.Shared.Next);
}
