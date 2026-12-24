using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The list box: one card, many values. Every card that takes a list uses this, so they all work the same.
public sealed partial class MainWindow
{
    // What a card can list, and how.
    private sealed record ListSpec(string Noun, IReadOnlyList<ListItem> Items, string Search)
    {
        // Ticked rows match the whole name. Cards that already compare whole names leave it off.
        public bool Exact { get; init; }
        // Several can be true at once, so "all of these" makes sense.
        public bool CanAll { get; init; }
        // What the game says right now, for one-click adding.
        public IReadOnlyList<ListItem> Here { get; init; } = [];
        public string HereLabel { get; init; } = "Around Now";
        public IReadOnlyList<ListItem> Recent { get; init; } = [];
        // Shown in green.
        public Func<ListItem, bool>? Now { get; init; }
        // The example in the box for typing it by hand. Blank leaves that box out.
        public string Typed { get; init; } = string.Empty;
        // Said when nothing is picked.
        public string Blank { get; init; } = "Nothing picked yet.";
        public Func<string, string>? Name { get; init; }
        // Called when a row is ticked, such as to play that sound.
        public Action<ListItem>? Ticked { get; init; }
    }

    private const int ListRowsMax = 200;
    private const int ListChipsMax = 8;
    private string listCard = string.Empty;
    private string listSearch = string.Empty;
    private string listPaste = string.Empty;
    private string listPasted = string.Empty;
    private bool listPicked;
    private bool listAllChips;

    private void EditList(Configuration cfg, Card card, ListSpec spec)
    {
        if (listCard != card.Id)
        {
            (listCard, listSearch, listPaste, listPasted) = (card.Id, string.Empty, string.Empty, string.Empty);
            listPicked = listAllChips = false;
        }
        SavedListRow(cfg, card);
        var parts = SavedLists.Get(card);
        var picked = parts.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var regex = !RandomPick.Can(card) && Match.IsRegex(card.Value ?? string.Empty, out _);

        if (spec.CanAll && parts.Count > 1)
        {
            var all = card.All ? 1 : 0;
            string[] ways = ["Any of These", "All of These"];
            ImGui.SetNextItemWidth(160);
            if (Ui.Combo("Match", ref all, ways, ways.Length)) { card.All = all == 1; cfg.Save(); }
            Ui.Tip("For this card only. Any: one of them is enough. All: every one has to be true at the same time.");
        }

        ListAdders(cfg, card, spec, picked);
        ListChips(cfg, card, spec, parts, regex);
        if (!regex && spec.Items.Count + spec.Search.Length > 0) ListRows(cfg, card, spec, picked);

        if (spec.Typed.Length == 0) return;
        if (regex) ImGui.SetNextItemOpen(true);
        if (!ImGui.TreeNode("Type It Instead")) return;
        MatchText(cfg, spec.Noun, v =>
        {
            card.Value = v;
            SavedLists.Changed(cfg.Lists, cfg.Flows, card);
        }, card.Value ?? string.Empty, spec.Typed, 8000);
        ImGui.TextWrapped("Typed words match any part of a name. Put | between them." + (spec.Exact ? " Ticked ones start with = and match the whole name." : string.Empty));
        ImGui.TreePop();
    }

    // + Current, Recent, and Paste a List.
    private void ListAdders(Configuration cfg, Card card, ListSpec spec, HashSet<string> picked)
    {
        var first = true;
        if (spec.Here.Count is 1 or 2)
        {
            foreach (var item in spec.Here)
            {
                if (picked.Contains(ValueList.Token(item, spec.Exact))) continue;
                Place($"+ Current: {item.Label}");
                if (ImGui.Button($"+ Current: {item.Label}##here{item.Key}")) Put([item]);
            }
        }
        else if (spec.Here.Count > 2) PickRow("+ " + spec.HereLabel, spec.Here);
        if (spec.Recent.Count > 0) PickRow("+ Recent", spec.Recent);

        if (spec.Items.Count == 0) return;
        Place("Paste a List...");
        if (ImGui.Button("Paste a List...")) { listPasted = string.Empty; ImGui.OpenPopup("pasteList"); }
        if (!ImGui.BeginPopup("pasteList")) return;
        Ui.Paragraph("##pasted", "One on each line, or with commas between them.", ref listPaste, 20000, new Vector2(320, 140));
        if (ImGui.Button("Add These") && listPaste.Trim().Length > 0)
        {
            var (found, missing) = ValueList.Paste(listPaste, spec.Items);
            if (found.Count > 0) Put(found);
            listPasted = $"Added {found.Count}." + (missing.Count == 0 ? string.Empty : $" Not found: {string.Join(", ", missing.Take(12))}{(missing.Count > 12 ? $", and {missing.Count - 12} more" : string.Empty)}.");
            listPaste = string.Join('\n', missing);
        }
        if (listPasted.Length > 0)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 320);
            ImGui.TextDisabled(listPasted);
            ImGui.PopTextWrapPos();
        }
        ImGui.EndPopup();

        void Place(string label)
        {
            if (!first) Ui.Next(Ui.ButtonWidth(label));
            first = false;
        }

        void PickRow(string label, IReadOnlyList<ListItem> items)
        {
            Place(label + "...");
            Pick(cfg, label, items.Select(i => i.Label).Distinct().ToList(), v => Put(items.Where(i => i.Label == v).Take(1)));
        }

        void Put(IEnumerable<ListItem> items) => AddTo(cfg, card, spec, items);
    }

    private void ListChips(Configuration cfg, Card card, ListSpec spec, List<string> parts, bool regex)
    {
        if (parts.Count == 0)
        {
            ImGui.TextDisabled(spec.Blank);
            return;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(regex ? "Regular Expression" : $"{parts.Count} Picked");
        NextButton("Clear");
        if (ImGui.Button("Clear"))
        {
            card.All = false;
            PutList(cfg, card, []);
            return;
        }
        if (SavedLists.Find(cfg.Lists, card) is not null) Ui.Tip("Empties the saved list too. To clear only this card, set Saved List to None first.");
        if (regex) return;

        var shown = listAllChips || parts.Count <= ListChipsMax + 1 ? parts.Count : ListChipsMax;
        for (var i = 0; i < shown; i++)
        {
            var label = (spec.Items.FirstOrDefault(r => ValueList.Token(r, spec.Exact).Equals(parts[i], StringComparison.OrdinalIgnoreCase))?.Label
                ?? ValueList.Name(parts[i], spec.Name)) + "  x";
            if (i > 0) NextButton(label);
            if (ImGui.SmallButton($"{label}##chip{i}"))
            {
                PutList(cfg, card, ValueList.Remove(parts, [parts[i]]));
            }
            Ui.Tip(spec.Exact && char.IsLetter(parts[i][0]) && !spec.Items.Any(r => r.Alone && r.Key.Equals(parts[i], StringComparison.OrdinalIgnoreCase))
                ? "Typed, so it matches any name with this in it. Click to take it off the list." : "Click to take it off the list.");
        }
        if (parts.Count <= ListChipsMax + 1) return;
        var more = listAllChips ? "Show Fewer" : $"+ {parts.Count - shown} More";
        NextButton(more);
        if (ImGui.SmallButton(more + "##more")) listAllChips = !listAllChips;
    }

    private void ListRows(Configuration cfg, Card card, ListSpec spec, HashSet<string> picked)
    {
        if (spec.Items.Count == 0)
        {
            ImGui.TextDisabled("The list isn't available right now.");
            return;
        }
        var only = Ui.CheckWidth("Only Picked") + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(Math.Max(110, ImGui.GetContentRegionAvail().X - only));
        ImGui.InputTextWithHint("##listSearch", spec.Search, ref listSearch, 40);
        Next(only);
        ImGui.Checkbox("Only Picked", ref listPicked);

        var height = Math.Min(260, (spec.Items.Count + 1) * ImGui.GetFrameHeightWithSpacing());
        if (ImGui.BeginChild("listRows", new Vector2(-1, height), true))
        {
            var searching = listSearch.Trim().Length > 0;
            if (searching || listPicked)
            {
                var found = ValueList.Search(spec.Items, listSearch).Where(i => !listPicked || On(i)).ToList();
                if (found.Count == 0) ImGui.TextDisabled(searching ? "Nothing matches. Try a shorter word." : "Nothing picked yet.");
                else if (searching && found.Count is > 1 and <= ListRowsMax) AllButton(found, $"Add All {found.Count}", $"Remove All {found.Count}", "found");
                Rows(found, "found");
            }
            else
            {
                var groups = spec.Items.GroupBy(i => i.Group).ToList();
                foreach (var group in groups)
                {
                    var rows = group.ToList();
                    if (group.Key.Length == 0) { Rows(rows, string.Empty); continue; }
                    var on = rows.Count(On);
                    var open = ImGui.TreeNodeEx($"{group.Key} ({(on > 0 ? $"{on} of " : string.Empty)}{rows.Count})###group{group.Key}", groups.Count == 1 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None);
                    if (rows.Count > 1)
                    {
                        ImGui.SameLine();
                        AllButton(rows, "Add All", "Remove All", group.Key);
                    }
                    if (!open) continue;
                    Rows(rows, group.Key);
                    ImGui.TreePop();
                }
            }
        }
        ImGui.EndChild();

        bool On(ListItem item) => picked.Contains(ValueList.Token(item, spec.Exact));

        void AllButton(List<ListItem> rows, string add, string remove, string id)
        {
            var all = rows.TrueForAll(On);
            if (!ImGui.SmallButton($"{(all ? remove : add)}##all{id}")) return;
            if (all) PutList(cfg, card, ValueList.Remove(SavedLists.Get(card), rows.Select(r => ValueList.Token(r, spec.Exact))));
            else AddTo(cfg, card, spec, rows.Where(r => !r.Alone));
        }

        void Rows(List<ListItem> rows, string id)
        {
            foreach (var item in rows.Take(ListRowsMax))
            {
                var on = On(item);
                var now = spec.Now?.Invoke(item) == true;
                if (now) ImGui.PushStyleColor(ImGuiCol.Text, Green);
                var clicked = ImGui.Checkbox($"{item.Label}##{id}{item.Key}", ref on);
                if (now) ImGui.PopStyleColor();
                if (item.Hint.Length > 0) Tip(now ? item.Hint + "\nTrue right now." : item.Hint);
                if (!clicked) continue;
                if (!on)
                {
                    PutList(cfg, card, ValueList.Remove(SavedLists.Get(card), [ValueList.Token(item, spec.Exact)]));
                    continue;
                }
                AddTo(cfg, card, spec, [item]);
                spec.Ticked?.Invoke(item);
            }
            if (rows.Count > ListRowsMax) ImGui.TextDisabled($"{rows.Count - ListRowsMax} more. Search to find them.");
        }
    }

    // A pattern gives way to a list.
    private static void AddTo(Configuration cfg, Card card, ListSpec spec, IEnumerable<ListItem> items)
    {
        var have = SavedLists.Get(card);
        if (!RandomPick.Can(card) && Match.IsRegex(card.Value ?? string.Empty, out _)) have = [];
        PutList(cfg, card, ValueList.Add(have, items, spec.Exact, spec.Items));
    }

    private static List<ListItem> Named(params string[] names) => names.Where(n => n.Length > 0).Distinct().Select(n => new ListItem(n, n)).ToList();
}
