using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// A scene is a flow that is on for as long as you leave it on: several changes in one switch, put back together. No Dalamud types, so it can be tested.
public static class Scenes
{
    public const string Folder = "Scenes";

    public sealed record Part(string Key, string Label, string Hint, Func<Card> Make);

    private static Card Do(string type, string value = "", string option = "", string extra = "", int number = 0, Action<Card>? more = null)
    {
        var card = Catalog.Make(Section.Do, type);
        (card.Value, card.Option, card.Extra, card.Number) = (value, option, extra, number);
        more?.Invoke(card);
        return card;
    }

    public static readonly IReadOnlyList<Part> Parts =
    [
        new("music", "Music Volume", "The game's own music, at 30.", () => Do(CardType.Setting, "SoundBgm", "System", "30")),
        new("bards", "Bard Music Volume", "Music that players perform, at 100.", () => Do(CardType.Setting, "SoundPerform", "System", "100")),
        new("look", "Outfit", "One of your Glamourer designs. You pick it on the card.", () => Catalog.Make(Section.Do, CardType.Glamour)),
        new("title", "Title", "A title over your name, through Honorific. You write it on the card.", () => Catalog.Make(Section.Do, CardType.Title)),
        new("moodle", "Moodle", "A temporary Moodle. You write it on the card.", () => Catalog.Make(Section.Do, CardType.MoodleMade)),
        new("walk", "Walk Instead of Run", "Handy indoors.", () => Do(CardType.Walk)),
        new("status", "Role-playing Status", "The status other players see on your name.", () => Do(CardType.Online, "rp")),
        new("comment", "Search Comment", "You write it on the card.", () => Do(CardType.SearchComment, more: c => c.Back = true)),
        new("hud", "HUD Layout", "Your second layout, unless you pick another.", () => Do(CardType.HudLayout, number: 2)),
    ];

    public static FlowItem Make(string? name, IEnumerable<string> parts)
    {
        var flow = new FlowItem
        {
            Name = string.IsNullOrWhiteSpace(name) ? "My Scene" : name.Trim(),
            Folder = Folder,
            Enabled = false,
            OnStop = StopMode.Revert,
            Notes = "Tick it on to start the scene, and off to put everything back.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "LoggedIn" });
        var wanted = parts.ToHashSet(StringComparer.Ordinal);
        flow.Cards.AddRange(Parts.Where(p => wanted.Contains(p.Key)).Select(p => p.Make()));
        return flow;
    }

    // ---------- one at a time ----------

    public static bool IsOne(IEnumerable<string> folders, string folder) => folders.Any(f => Folders.Clean(f).Equals(Folders.Clean(folder), StringComparison.OrdinalIgnoreCase));

    // In these folders, the flow you just switched on switches the others off. was is who was on last time.
    public static bool Settle(IReadOnlyList<FlowItem> flows, IReadOnlyList<string> folders, HashSet<string> was)
    {
        var changed = false;
        foreach (var folder in folders)
        {
            var on = flows.Where(f => f.Enabled && Folders.Under(f.FolderKey, folder)).ToList();
            if (on.Count < 2) continue;
            var stays = on.Find(f => !was.Contains(f.Id)) ?? on[0];
            foreach (var other in on.Where(f => f != stays)) other.Enabled = false;
            changed = true;
        }
        if (folders.Count > 0)
        {
            was.Clear();
            was.UnionWith(flows.Where(f => f.Enabled).Select(f => f.Id));
        }
        return changed;
    }
}
