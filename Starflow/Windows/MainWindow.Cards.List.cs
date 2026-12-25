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
        // Which field of the card the list is in.
        public ListField At { get; init; }
        // The example in the box for adding a name of your own. Blank leaves that box out.
        public string Own { get; init; } = string.Empty;
        // The card compares whole names, typed ones too.
        public bool Whole { get; init; }
        // Said when there are no rows to show.
        public string Empty { get; init; } = "The list isn't available right now.";
        public float Tall { get; init; } = 260;
        // A much longer list, searched from three letters on. Null while it loads.
        public Func<IReadOnlyList<ListItem>?>? More { get; init; }
        // Groups start open.
        public bool Open { get; init; }
    }

    // What is typed and opened in one list box. A card can have two of them.
    private sealed class ListState
    {
        public string Search = string.Empty;
        public string Paste = string.Empty;
        public string Pasted = string.Empty;
        public string Own = string.Empty;
        public bool Picked;
        public bool AllChips;
        // What the last search in the longer list found.
        public string FoundFor = string.Empty;
        public List<ListItem> Found = [];
    }

    private const int ListRowsMax = 200;
    private const int ListChipsMax = 8;
    private string listCard = string.Empty;
    private readonly Dictionary<ListField, ListState> listStates = [];

    private void EditList(Configuration cfg, Card card, ListSpec spec)
    {
        if (listCard != card.Id)
        {
            listCard = card.Id;
            listStates.Clear();
        }
        if (!listStates.TryGetValue(spec.At, out var state)) listStates[spec.At] = state = new ListState();
        ImGui.PushID((int)spec.At);
        ListBody(cfg, card, spec, state);
        ImGui.PopID();
    }

    private static bool ListRegex(Card card, ListField at) => !(at == ListField.Value && RandomPick.Can(card)) && Match.IsRegex(SavedLists.Raw(card, at), out _);

    private void ListBody(Configuration cfg, Card card, ListSpec spec, ListState state)
    {
        SavedListRow(cfg, card, spec.At);
        var parts = SavedLists.Get(card, spec.At);
        var picked = parts.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var regex = ListRegex(card, spec.At);

        if (spec.CanAll && parts.Count > 1)
        {
            var all = card.All ? 1 : 0;
            string[] ways = ["Any of These", "All of These"];
            ImGui.SetNextItemWidth(160);
            if (Ui.Combo("Match", ref all, ways, ways.Length)) { card.All = all == 1; cfg.Save(); }
            Ui.Tip("For this card only. Any: one of them is enough. All: every one has to be true at the same time.");
        }

        ListAdders(cfg, card, spec, state, picked);
        if (spec.Own.Length > 0) ListOwn(cfg, card, spec, state);
        ListChips(cfg, card, spec, state, parts, regex);
        if (!regex && spec.Items.Count + spec.Search.Length > 0) ListRows(cfg, card, spec, state, picked);

        if (spec.Typed.Length == 0) return;
        if (regex) ImGui.SetNextItemOpen(true);
        if (!ImGui.TreeNode("Type It Instead")) return;
        MatchText(cfg, spec.Noun, v =>
        {
            SavedLists.Raw(card, spec.At, v);
            SavedLists.Changed(cfg.Lists, cfg.Flows, card, spec.At);
        }, SavedLists.Raw(card, spec.At), spec.Typed, 8000);
        ImGui.TextWrapped(spec.Whole ? "Put | between names. Each one has to be the whole name, unless you write a /regex/."
            : "Typed words match any part of a name. Put | between them." + (spec.Exact ? " Ticked ones start with = and match the whole name." : string.Empty));
        ImGui.TreePop();
    }

    // + Current, Recent, and Paste a List.
    private void ListAdders(Configuration cfg, Card card, ListSpec spec, ListState state, HashSet<string> picked)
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

        if (spec.Items.Count + spec.Own.Length == 0) return;
        Place("Paste a List...");
        if (ImGui.Button("Paste a List...")) { state.Pasted = string.Empty; ImGui.OpenPopup("pasteList"); }
        if (!ImGui.BeginPopup("pasteList")) return;
        Ui.Paragraph("##pasted", "One on each line, or with commas between them.", ref state.Paste, 20000, new Vector2(320, 140));
        if (ImGui.Button("Add These") && state.Paste.Trim().Length > 0)
        {
            var (found, missing) = ValueList.Paste(state.Paste, spec.More?.Invoke() ?? spec.Items);
            if (spec.Own.Length > 0)
            {
                // Names don't have to be on the list, so all of them go in.
                var had = SavedLists.Get(card, spec.At).Count;
                AddOwn(cfg, card, spec, state.Paste);
                (found, missing) = (new ListItem[Math.Max(0, SavedLists.Get(card, spec.At).Count - had)].ToList(), []);
            }
            else if (found.Count > 0) Put(found);
            state.Pasted = $"Added {found.Count}." + (missing.Count == 0 ? string.Empty : $" Not found: {string.Join(", ", missing.Take(12))}{(missing.Count > 12 ? $", and {missing.Count - 12} more" : string.Empty)}.");
            state.Paste = string.Join('\n', missing);
        }
        if (state.Pasted.Length > 0)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 320);
            ImGui.TextDisabled(state.Pasted);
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

    // A name of your own, for lists the game can't fill, such as players.
    private static void ListOwn(Configuration cfg, Card card, ListSpec spec, ListState state)
    {
        const string add = "+ Add Name";
        var width = Ui.ButtonWidth(add) + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(Math.Clamp(ImGui.GetContentRegionAvail().X - width, 110, 260));
        var enter = ImGui.InputTextWithHint("##own", spec.Own, ref state.Own, 80, ImGuiInputTextFlags.EnterReturnsTrue);
        Tip(spec.Whole ? "The whole name, as the game writes it. Commas between several." : "A whole name, or part of one to match any name with it in. Commas between several.");
        Next(width);
        if (!ImGui.Button(add) && !enter) return;
        if (state.Own.Trim().Length == 0) return;
        AddOwn(cfg, card, spec, state.Own);
        state.Own = string.Empty;
    }

    private void ListChips(Configuration cfg, Card card, ListSpec spec, ListState state, List<string> parts, bool regex)
    {
        if (parts.Count == 0)
        {
            if (!SavedLists.FitsNothing(card, spec.At))
            {
                ImGui.TextDisabled(spec.Blank);
                return;
            }
            Ui.Wrapped(Amber, "The saved list is empty, so nothing fits this card.");
            if (SavedLists.Find(cfg.Lists, card, spec.At) is null && ImGui.SmallButton("Allow Any"))
            {
                SavedLists.Raw(card, spec.At, string.Empty);
                cfg.Save();
            }
            return;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(regex ? "Regular Expression" : $"{parts.Count} Picked");
        NextButton("Clear");
        if (ImGui.Button("Clear"))
        {
            if (spec.CanAll) card.All = false;
            PutList(cfg, card, [], spec.At);
            return;
        }
        if (SavedLists.Find(cfg.Lists, card, spec.At) is not null) Ui.Tip("Empties the saved list too. To clear only this card, set Saved List to None first.");
        if (regex) return;

        var shown = state.AllChips || parts.Count <= ListChipsMax + 1 ? parts.Count : ListChipsMax;
        for (var i = 0; i < shown; i++)
        {
            var label = (spec.Items.FirstOrDefault(r => ValueList.Is(r, parts[i], spec.Exact))?.Label
                ?? ValueList.Name(parts[i], spec.Name)) + "  x";
            if (i > 0) NextButton(label);
            if (ImGui.SmallButton($"{label}##chip{i}"))
            {
                PutList(cfg, card, ValueList.Remove(parts, [parts[i]]), spec.At);
            }
            Ui.Tip(spec.Exact && !spec.Whole && char.IsLetter(parts[i][0]) && !spec.Items.Any(r => (r.Alone || r.Word) && r.Key.Equals(parts[i], StringComparison.OrdinalIgnoreCase))
                ? "Typed, so it matches any name with this in it. Click to take it off the list." : "Click to take it off the list.");
        }
        if (parts.Count <= ListChipsMax + 1) return;
        var more = state.AllChips ? "Show Fewer" : $"+ {parts.Count - shown} More";
        NextButton(more);
        if (ImGui.SmallButton(more + "##more")) state.AllChips = !state.AllChips;
    }

    private void ListRows(Configuration cfg, Card card, ListSpec spec, ListState state, HashSet<string> picked)
    {
        if (spec.Items.Count == 0)
        {
            ImGui.TextDisabled(spec.Empty);
            return;
        }
        // A handful of rows needs no search.
        if (spec.Search.Length > 0)
        {
            var only = Ui.CheckWidth("Only Picked") + ImGui.GetStyle().ItemSpacing.X;
            ImGui.SetNextItemWidth(Math.Max(110, ImGui.GetContentRegionAvail().X - only));
            ImGui.InputTextWithHint("##listSearch", spec.Search, ref state.Search, 40);
            Next(only);
            ImGui.Checkbox("Only Picked", ref state.Picked);
        }

        var height = Math.Min(spec.Tall, (spec.Items.Count + 1) * ImGui.GetFrameHeightWithSpacing());
        if (ImGui.BeginChild("listRows", new Vector2(-1, height), true))
        {
            var searching = state.Search.Trim().Length > 0;
            if (searching || state.Picked)
            {
                var found = Wide(spec, state).Where(i => !state.Picked || On(i)).ToList();
                if (found.Count == 0) ImGui.TextDisabled(searching && spec.More is not null && state.Search.Trim().Length < 3 ? "Type three letters or more to search everything." : searching ? "Nothing matches. Try a shorter word." : "Nothing picked yet.");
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
                    var open = ImGui.TreeNodeEx($"{group.Key} ({(on > 0 ? $"{on} of " : string.Empty)}{rows.Count})###group{group.Key}", groups.Count == 1 || spec.Open ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None);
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

        // Where whole names are compared, one typed before this list was here is as good as ticked.
        bool On(ListItem item) => picked.Count > 0 && (picked.Contains(ValueList.Token(item, spec.Exact)) || (spec.Whole && picked.Contains(item.Key)));

        IEnumerable<string> Tokens(ListItem item) => spec.Whole ? [ValueList.Token(item, spec.Exact), item.Key] : [ValueList.Token(item, spec.Exact)];

        void AllButton(List<ListItem> rows, string add, string remove, string id)
        {
            var all = rows.TrueForAll(On);
            if (!ImGui.SmallButton($"{(all ? remove : add)}##all{id}")) return;
            if (all) PutList(cfg, card, ValueList.Remove(SavedLists.Get(card, spec.At), rows.SelectMany(Tokens)), spec.At);
            else AddTo(cfg, card, spec, rows.Where(r => !r.Alone && !On(r)));
        }

        void Rows(List<ListItem> rows, string id)
        {
            foreach (var item in rows.Take(ListRowsMax))
            {
                var on = On(item);
                var now = spec.Now?.Invoke(item) == true;
                if (now) ImGui.PushStyleColor(ImGuiCol.Text, Green);
                var clicked = ImGui.Checkbox($"{item.Label}##{id}{item.Group}{item.Key}", ref on);
                if (now) ImGui.PopStyleColor();
                if (item.Hint.Length > 0) Tip(now ? item.Hint + "\nTrue right now." : item.Hint);
                if (!clicked) continue;
                if (!on)
                {
                    PutList(cfg, card, ValueList.Remove(SavedLists.Get(card, spec.At), Tokens(item)), spec.At);
                    continue;
                }
                AddTo(cfg, card, spec, [item]);
                spec.Ticked?.Invoke(item);
            }
            if (rows.Count > ListRowsMax) ImGui.TextDisabled($"{rows.Count - ListRowsMax} more. Search to find them.");
        }
    }

    // The rows a search finds, with the longer list's after them.
    private static List<ListItem> Wide(ListSpec spec, ListState state)
    {
        var near = ValueList.Search(spec.Items, state.Search);
        var text = state.Search.Trim();
        if (spec.More is null || text.Length < 3 || spec.More() is not { } all) return near;
        if (state.FoundFor != text) (state.FoundFor, state.Found) = (text, ValueList.Search(all, text));
        var have = near.Select(i => i.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        near.AddRange(state.Found.Where(i => !have.Contains(i.Key)));
        return near;
    }

    // A pattern gives way to a list.
    private static void AddTo(Configuration cfg, Card card, ListSpec spec, IEnumerable<ListItem> items)
    {
        PutList(cfg, card, ValueList.Add(Have(card, spec.At), items, spec.Exact, spec.Items), spec.At);
    }

    // Names typed by hand.
    private static void AddOwn(Configuration cfg, Card card, ListSpec spec, string text) =>
        PutList(cfg, card, ValueList.Own(Have(card, spec.At), text, spec.Items, spec.Exact, spec.Whole), spec.At);

    private static List<string> Have(Card card, ListField at) => ListRegex(card, at) ? [] : SavedLists.Get(card, at);

    private static List<ListItem> Named(params string[] names) => names.Where(n => n.Length > 0).Distinct().Select(n => new ListItem(n, n)).ToList();
}
