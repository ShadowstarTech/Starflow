using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Which players a card is about. Every card that takes names uses this, on top of the list box.
public sealed partial class MainWindow
{
    // noun is the heading, such as From. blank says what no names means. recent are the ones this card has just seen.
    // whole: the card compares whole names only.
    private void EditPeople(Configuration cfg, Card card, World here, string noun, string blank, IEnumerable<string>? recent = null,
        bool whole = false, ListField at = ListField.Extra, IReadOnlyList<ListItem>? more = null, string current = "", string none = "Anyone")
    {
        var names = CardTable.Names(card, at);
        if (!ImGui.TreeNodeEx($"{noun}: {CardTable.Or(names, none)}###people{at}", ImGuiTreeNodeFlags.DefaultOpen)) return;
        EditList(cfg, card, new ListSpec("Names", PeopleRows(here, recent, more), "Search the players here")
        {
            At = at,
            Exact = true,
            Whole = whole,
            Own = "First Last",
            Here = Named(current),
            Typed = whole ? "Name | Other Name | /regex/" : "Name | part of a name | /regex/",
            Blank = blank,
            Empty = "Nobody around right now. Type a name above.",
            Tall = 170,
            Open = true,
        });
        ImGui.TreePop();
    }

    // By name, not by distance, so a row stays put while people walk around.
    private static List<ListItem> PeopleRows(World here, IEnumerable<string>? recent, IReadOnlyList<ListItem>? more)
    {
        var rows = Group("Recent", recent ?? []);
        rows.AddRange(Group("Your Party", here.Party.Select(u => u.Name)));
        foreach (var p in here.People.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
            rows.Add(new ListItem(p.Name, p.Name, "Around You", $"{p.Far:0} yalms away{(p.World.Length > 0 ? ", from " + p.World : string.Empty)}."));
        if (more is not null) rows.AddRange(more);
        return rows;
    }

    private static List<ListItem> Group(string group, IEnumerable<string> names) => names.Select(n => n.Split('@')[0].Trim()).Where(n => n.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new ListItem(n, n, group)).ToList();
}
