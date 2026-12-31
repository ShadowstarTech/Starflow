using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// A named list that several cards share. Kind says which cards it fits, so a zone list isn't offered on a weather card.
[Serializable]
public sealed class SavedList
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public List<string> Values { get; set; } = [];
}

// Where on a card a list is. Most are in Value. Who a card listens to is in Extra, and some keep one more in Detail.
public enum ListField { Value, Extra, Detail }

// Cards keep their own copy of the values, and the list's id. So a shared flow carries the values with it, and a flow
// still works after its list is deleted. A change on one card goes to the list, and from there to the other cards.
// No Dalamud types, so it can be tested.
public static class SavedLists
{
    public const int NameMax = 40;

    // Set by the plugin. A list's name by its id, or blank.
    public static Func<string, string> NameById { get; set; } = _ => string.Empty;

    // Player names, whichever card and field they are on.
    public const string Players = "people";

    private static readonly ListField[] Fields = [ListField.Value, ListField.Extra, ListField.Detail];

    public static string NameOf(Card card, ListField at = ListField.Value) => Tie(card, at) is { Length: > 0 } id ? NameById(id) : string.Empty;

    // The id of the list this field comes from, or blank.
    public static string Tie(Card card, ListField at) => at switch { ListField.Extra => card.ExtraListId, ListField.Detail => card.DetailListId, _ => card.ListId } ?? string.Empty;

    public static void Tie(Card card, ListField at, string id)
    {
        if (at == ListField.Extra) card.ExtraListId = id.Length > 0 ? id : null;
        else if (at == ListField.Detail) card.DetailListId = id.Length > 0 ? id : null;
        else card.ListId = id;
    }

    // For a card that leaves here. The values stay on it.
    public static void Untie(Card card)
    {
        foreach (var at in Fields) Tie(card, at, string.Empty);
    }

    public static string Raw(Card card, ListField at) => at switch { ListField.Extra => card.Extra, ListField.Detail => card.Detail, _ => card.Value } ?? string.Empty;

    public static void Raw(Card card, ListField at, string text)
    {
        if (at == ListField.Extra) card.Extra = text;
        else if (at == ListField.Detail) card.Detail = text;
        else card.Value = text;
    }

    // Which lists fit a card. Blank when it can't use one.
    public static string Kind(Card card, ListField at = ListField.Value)
    {
        if (CardTable.Find(card.Type) is not { } info) return string.Empty;
        if (at == ListField.Extra) return info.Typed.HasFlag(TypedText.Names) ? Players : card.Type == CardType.Bags && card.Option == Belongings.Item ? "items" : string.Empty;
        if (at == ListField.Detail) return People.Asks(card) is null ? string.Empty : People.Pick(card.Option, People.DoingKeys) == "at-name" ? Players : CardType.Effect;
        if (card.Type == CardType.NearbyName) return Players;
        if (info.Condition) return card.Type;
        if (card.Type is CardType.Minion or CardType.MountUse or CardType.AccessoryUse) return card.Option == OwnedPick.Random ? card.Type : string.Empty;
        if (!RandomPick.Can(card)) return string.Empty;
        return card.Type switch
        {
            // Words are words, wherever they show up.
            CardType.Notice or CardType.Toast or CardType.Banner or CardType.Speak or CardType.SearchComment or CardType.PartyFinder => "text",
            CardType.Sound => "sound:" + Sounds.Kind(card),
            CardType.Moodle or CardType.PlayerAction => $"{card.Type}:{card.Option}",
            _ => card.Type,
        };
    }

    public static List<string> Get(Card card, ListField at = ListField.Value) =>
        at == ListField.Value && RandomPick.Can(card) ? RandomPick.Pool(card) : ValueList.Parts(Raw(card, at)).FindAll(p => p != Nothing);

    public static void Put(Card card, IEnumerable<string> values, ListField at = ListField.Value)
    {
        if (at == ListField.Value && RandomPick.Can(card)) RandomPick.Put(card, values);
        else
        {
            var text = string.Join('|', values);
            Raw(card, at, text.Length == 0 && Tie(card, at).Length > 0 && BlankIsAny(card, at) ? Nothing : text);
        }
    }

    // Blank means anyone, or anything. A saved list that runs empty must not turn into that, since the card may be one
    // that accepts invites. So the field holds this instead, which fits nobody.
    private const string Nothing = "=";

    public static bool FitsNothing(Card card, ListField at) => Raw(card, at).Trim() == Nothing;

    private static bool BlankIsAny(Card card, ListField at) =>
        at == ListField.Extra || (at == ListField.Value && CardTable.Find(card.Type) is { Condition: true, BlankOk: true });

    // Every field that comes from a list, or from this one.
    private static IEnumerable<(Card Card, ListField At)> Tied(IEnumerable<FlowItem> flows, string id = "") =>
        flows.SelectMany(f => f.Cards).SelectMany(c => Fields.Select(at => (Card: c, At: at)))
            .Where(t => Tie(t.Card, t.At) is { Length: > 0 } tie && (id.Length == 0 || tie == id));

    // Keeps this card's values under a name, and ties the card to it.
    public static SavedList Save(List<SavedList> lists, Card card, string name, ListField at = ListField.Value)
    {
        var kind = Kind(card, at);
        var list = new SavedList { Name = Free(lists, kind, name), Kind = kind, Values = Get(card, at) };
        lists.Add(list);
        Tie(card, at, list.Id);
        return list;
    }

    public static void Use(Card card, SavedList list, ListField at = ListField.Value)
    {
        Tie(card, at, list.Id);
        Put(card, list.Values, at);
    }

    // The values on this card were changed by hand. The list follows, and so does every other card that uses it.
    // This card is left as it is, since someone may still be typing in it.
    public static void Changed(List<SavedList> lists, IEnumerable<FlowItem> flows, Card card, ListField at = ListField.Value)
    {
        if (Find(lists, card, at) is not { } list) return;
        list.Values = Get(card, at);
        foreach (var (other, field) in Tied(flows, list.Id).Where(t => t.Card != card || t.At != at).ToList()) Put(other, list.Values, field);
    }

    // Lines cards up with their lists, after an import, a restore, or a deleted list. True when something changed.
    public static bool Tidy(List<SavedList> lists, IEnumerable<FlowItem> flows)
    {
        var changed = false;
        foreach (var (card, at) in Tied(flows).ToList())
        {
            if (Find(lists, card, at) is not { } list)
            {
                Tie(card, at, string.Empty);
                changed = true;
            }
            else if (!Get(card, at).SequenceEqual(list.Values))
            {
                Put(card, list.Values, at);
                changed = true;
            }
        }
        return changed;
    }

    // Flows from a backup, a file, or someone else keep what is on them. A card stays tied to a list only when the two agree.
    public static void Arrive(List<SavedList> lists, IEnumerable<FlowItem> flows)
    {
        foreach (var (card, at) in Tied(flows).ToList())
        {
            if (Find(lists, card, at) is not { } list || !Get(card, at).SequenceEqual(list.Values)) Tie(card, at, string.Empty);
        }
    }

    // Lists a player can be put on, by name.
    public static List<SavedList> OfPlayers(List<SavedList> lists) =>
        lists.Where(l => l.Kind == Players).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();

    // Names on a list have no world. A picked one is "=First Last".
    public static bool Holds(SavedList list, string who) => list.Values.Exists(v => v.TrimStart('=').Trim().Equals(who.Split('@')[0].Trim(), StringComparison.OrdinalIgnoreCase));

    // Puts a player on a list or takes them off, and every card that uses the list follows. True when they are on it now.
    public static bool Switch(IEnumerable<FlowItem> flows, SavedList list, string who)
    {
        var name = who.Split('@')[0].Trim();
        if (name.Length == 0) return false;
        var on = !Holds(list, name);
        list.Values = on ? [.. list.Values, "=" + name] : list.Values.FindAll(v => !v.TrimStart('=').Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
        foreach (var (card, at) in Tied(flows, list.Id).ToList()) Put(card, list.Values, at);
        return on;
    }

    public static int Uses(IEnumerable<FlowItem> flows, string id) => Tied(flows, id).Select(t => t.Card).Distinct().Count();

    // The cards keep what is on them.
    public static void Delete(List<SavedList> lists, IEnumerable<FlowItem> flows, string id)
    {
        lists.RemoveAll(l => l.Id == id);
        foreach (var (card, at) in Tied(flows, id).ToList()) Tie(card, at, string.Empty);
    }

    // The list a card is tied to, while it still fits the card.
    public static SavedList? Find(List<SavedList> lists, Card card, ListField at = ListField.Value) =>
        Tie(card, at) is { Length: > 0 } id ? lists.Find(l => l.Id == id && l.Kind == Kind(card, at)) : null;

    public static string Free(List<SavedList> lists, string kind, string name, string self = "")
    {
        var wanted = name.Trim();
        if (wanted.Length == 0) wanted = "List";
        if (wanted.Length > NameMax) wanted = wanted[..NameMax].TrimEnd();
        var free = wanted;
        for (var i = 2; lists.Exists(l => l.Id != self && l.Kind == kind && l.Name.Equals(free, StringComparison.OrdinalIgnoreCase)); i++) free = $"{wanted} {i}";
        return free;
    }
}
