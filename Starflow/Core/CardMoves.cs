using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Copying a card, and moving it between sections. When and Until take the same cards, and so do Do and After.
// No Dalamud types, so it can be tested.
public static class CardMoves
{
    public static bool IsCondition(Section section) => section is Section.When or Section.Until;

    // The other section that takes the same cards.
    public static Section Other(Section section) => section switch
    {
        Section.When => Section.Until,
        Section.Until => Section.When,
        Section.Do => Section.After,
        _ => Section.Do,
    };

    public static bool Fits(Card card, Section section) => IsCondition(card.Section) == IsCondition(section);

    // Adds a copy at the end of a section, or right after another card.
    public static Card? Paste(FlowItem flow, Card copied, Section section, Card? after = null)
    {
        if (!Fits(copied, section)) return null;
        var card = copied.Copy();
        card.Section = section;
        if (after is null) card.Pick = PickFor(flow, section);
        var at = after is null ? -1 : flow.Cards.IndexOf(after);
        if (at < 0) flow.Cards.Add(card);
        else flow.Cards.Insert(at + 1, card);
        return card;
    }

    public static Card? Duplicate(FlowItem flow, Card card) => Paste(flow, card, card.Section, card);

    // To the end of the other section. It stays the same card, so its editor stays open.
    public static void MoveTo(FlowItem flow, Card card, Section section)
    {
        if (card.Section != section) Place(flow, card, section, null);
    }

    // Puts a card right before another one, or at the end of a section. False when that changes nothing.
    public static bool Place(FlowItem flow, Card card, Section section, Card? next)
    {
        if (!Fits(card, section) || card == next || !flow.Cards.Contains(card)) return false;
        var before = flow.In(section);
        var at = before.IndexOf(card);
        if (at >= 0 && (at + 1 < before.Count ? before[at + 1] : null) == next) return false;
        flow.Cards.Remove(card);
        if (card.Section != section) card.Pick = PickFor(flow, section);
        card.Section = section;
        var to = next is null ? -1 : flow.Cards.IndexOf(next);
        if (to < 0) flow.Cards.Add(card);
        else flow.Cards.Insert(to, card);
        return true;
    }

    // A section set to One at Random takes a new card into the pick. Any other runs it every time.
    private static string PickFor(FlowItem flow, Section section)
    {
        var groups = flow.In(section).Select(Picks.Group).Distinct(StringComparer.Ordinal).ToList();
        return groups.Count == 1 ? groups[0] : string.Empty;
    }
}
