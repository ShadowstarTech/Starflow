using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;

namespace Starflow.Windows;

// Card editor: shared fields and pickers used by every card.
public sealed partial class MainWindow
{
    private static string[] StatusNames()
    {
        try
        {
            return Plugin.DataManager.GetExcelSheet<OnlineStatus>()
                .Select(r => r.Name.ToString())
                .Where(n => n.Length > 0)
                .Distinct()
                .OrderBy(n => n)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static HashSet<string> Words(string? value) =>
        (value ?? string.Empty).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string AddWord(string? value, string word)
    {
        var words = Words(Match.IsRegex(value ?? string.Empty, out _) ? string.Empty : value);
        words.Add(word);
        return string.Join('|', words);
    }

    private static void TokenHint(string text, World here)
    {
        ImGui.TextDisabled("You can use tokens like {zone} and {job}. Help lists them all.");
        if ((text ?? string.Empty).Contains('{')) ImGui.TextWrapped("Now: " + Tokens.Fill(text ?? string.Empty, here));
    }

    // "Current: ..." fills the card's value with what the game says now.
    private static void Fill(Configuration cfg, Card card, string value, string? shown = null)
    {
        if (!Ui.Current(value, shown, card.Type + (shown ?? string.Empty))) return;
        card.Value = value;
        cfg.Save();
    }

    private static string findText = string.Empty;

    private static void Pick(Configuration cfg, string label, IReadOnlyList<string> items, Action<string> set)
    {
        if (items.Count == 0) return;
        if (ImGui.Button(label + "...")) { findText = string.Empty; ImGui.OpenPopup("pick:" + label); }
        if (!ImGui.BeginPopup("pick:" + label)) return;
        // A long list gets a search box.
        if (items.Count > 20)
        {
            if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
            ImGui.SetNextItemWidth(320);
            ImGui.InputTextWithHint("##find", "Search", ref findText, 40);
        }
        ImGui.BeginChild("scroll", new Vector2(320, Math.Min(360, items.Count * ImGui.GetTextLineHeightWithSpacing() + 8)), false);
        foreach (var item in items)
        {
            if (findText.Length > 0 && !item.Contains(findText.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            if (!ImGui.Selectable(item)) continue;
            set(item);
            cfg.Save();
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndChild();
        ImGui.EndPopup();
    }

    private static void Flag(Configuration cfg, Card card, string label, string on, string off)
    {
        var value = card.Flag;
        if (ImGui.Checkbox(label, ref value)) { card.Flag = value; cfg.Save(); }
        ImGui.TextDisabled(value ? on : off);
    }

    private static void Text(Configuration cfg, string label, Action<string> set, string current, string hint)
    {
        var value = current ?? string.Empty;
        if (!ImGui.InputTextWithHint(label, hint, ref value, 240)) return;
        set(value);
        cfg.Save();
    }

    // A text field that matches words or a /regex/. A pattern that does not compile shows why.
    private static void MatchText(Configuration cfg, string label, Action<string> set, string current, string hint)
    {
        Text(cfg, label, set, current, hint);
        var error = Match.RegexError(current ?? string.Empty);
        if (error is not null) Ui.Wrapped(Red, "Regex: " + error);
        else if (Match.IsRegex(current ?? string.Empty, out _)) ImGui.TextDisabled("Regular expression, no case.");
    }

    private static void Int(Configuration cfg, string label, int current, Action<int> set)
    {
        var value = current;
        if (!ImGui.InputInt(label, ref value)) return;
        set(value);
        cfg.Save();
    }

    private static void Seconds(Configuration cfg, string label, float current, float min, float max, Action<float> set, bool whole = true, string tip = "")
    {
        var value = current;
        if (!Ui.Seconds(label, ref value, max, min, whole, tip)) return;
        set(value);
        cfg.Save();
    }

    // How long a card about something that just happened stays true.
    private static void StaysTrue(Configuration cfg, Card card, int usual = 5) =>
        Seconds(cfg, "Stays True For", card.Number <= 0 ? usual : card.Number, 1, 120, v => card.Number = (int)v, tip: "How long this card counts as true after it happens.");

    private static void Combo(Configuration cfg, string label, string[] items, Action<string> set, string current)
    {
        var index = Math.Max(0, Array.FindIndex(items, i => i.Equals(current, StringComparison.OrdinalIgnoreCase)));
        if (!Ui.Combo(label, ref index, items, items.Length)) return;
        set(items[index]);
        cfg.Save();
    }
}
