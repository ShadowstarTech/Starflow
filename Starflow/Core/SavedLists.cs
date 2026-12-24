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

// Cards keep their own copy of the values, and the list's id. So a shared flow carries the values with it, and a flow
// still works after its list is deleted. A change on one card goes to the list, and from there to the other cards.
// No Dalamud types, so it can be tested.
public static class SavedLists
{
    public const int NameMax = 40;

    // Set by the plugin. A list's name by its id, or blank.
    public static Func<string, string> NameById { get; set; } = _ => string.Empty;

    public static string NameOf(Card card) => string.IsNullOrEmpty(card.ListId) ? string.Empty : NameById(card.ListId);

    // Which lists fit a card. Blank when it can't use one.
    public static string Kind(Card card)
    {
        if (CardTable.Find(card.Type) is not { } info) return string.Empty;
        if (info.Condition) return card.Type;
        if (card.Type is CardType.Minion or CardType.MountUse or CardType.AccessoryUse) return card.Option == OwnedPick.Random ? card.Type : string.Empty;
        if (!RandomPick.Can(card)) return string.Empty;
        return card.Type switch
        {
            // Words are words, wherever they show up.
            CardType.Notice or CardType.Toast or CardType.Banner or CardType.Speak or CardType.SearchComment => "text",
            CardType.Sound => "sound:" + Sounds.Kind(card),
            CardType.Moodle or CardType.PlayerAction => $"{card.Type}:{card.Option}",
            _ => card.Type,
        };
    }

    public static List<string> Get(Card card) => RandomPick.Can(card) ? RandomPick.Pool(card) : ValueList.Parts(card.Value);

    public static void Put(Card card, IEnumerable<string> values)
    {
        if (RandomPick.Can(card)) RandomPick.Put(card, values);
        else card.Value = string.Join('|', values);
    }

    // Keeps this card's values under a name, and ties the card to it.
    public static SavedList Save(List<SavedList> lists, Card card, string name)
    {
        var kind = Kind(card);
        var list = new SavedList { Name = Free(lists, kind, name), Kind = kind, Values = Get(card) };
        lists.Add(list);
        card.ListId = list.Id;
        return list;
    }

    public static void Use(Card card, SavedList list)
    {
        card.ListId = list.Id;
        Put(card, list.Values);
    }

    // The values on this card were changed by hand. The list follows, and so does every other card that uses it.
    // This card is left as it is, since someone may still be typing in it.
    public static void Changed(List<SavedList> lists, IEnumerable<FlowItem> flows, Card card)
    {
        if (Find(lists, card) is not { } list) return;
        list.Values = Get(card);
        foreach (var other in flows.SelectMany(f => f.Cards).Where(c => c.ListId == list.Id && c != card)) Put(other, list.Values);
    }

    // Lines cards up with their lists, after an import, a restore, or a deleted list. True when something changed.
    public static bool Tidy(List<SavedList> lists, IEnumerable<FlowItem> flows)
    {
        var changed = false;
        foreach (var card in flows.SelectMany(f => f.Cards).Where(c => !string.IsNullOrEmpty(c.ListId)))
        {
            if (Find(lists, card) is not { } list)
            {
                card.ListId = string.Empty;
                changed = true;
            }
            else if (!Get(card).SequenceEqual(list.Values))
            {
                Put(card, list.Values);
                changed = true;
            }
        }
        return changed;
    }

    // Flows from a backup, a file, or someone else keep what is on them. A card stays tied to a list only when the two agree.
    public static void Arrive(List<SavedList> lists, IEnumerable<FlowItem> flows)
    {
        foreach (var card in flows.SelectMany(f => f.Cards).Where(c => !string.IsNullOrEmpty(c.ListId)))
        {
            if (Find(lists, card) is not { } list || !Get(card).SequenceEqual(list.Values)) card.ListId = string.Empty;
        }
    }

    public static int Uses(IEnumerable<FlowItem> flows, string id) => flows.Sum(f => f.Cards.Count(c => c.ListId == id));

    // The cards keep what is on them.
    public static void Delete(List<SavedList> lists, IEnumerable<FlowItem> flows, string id)
    {
        lists.RemoveAll(l => l.Id == id);
        foreach (var card in flows.SelectMany(f => f.Cards).Where(c => c.ListId == id)) card.ListId = string.Empty;
    }

    // The list a card is tied to, while it still fits the card.
    public static SavedList? Find(List<SavedList> lists, Card card) =>
        string.IsNullOrEmpty(card.ListId) ? null : lists.Find(l => l.Id == card.ListId && l.Kind == Kind(card));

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
