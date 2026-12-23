using static Starflow.CardTable;

namespace Starflow;

// Do: outfits and mods, through Glamourer and Penumbra.
internal static class LookCards
{
    private const string Group = "Looks";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Glamour, "Glamourer Design", "Apply a design to you", Group) with
        {
            Gap = c => NeedsValue(c, "design"),
            Chip = c => $"Glamour {Or(c.Value, "design")}",
            Needs = _ => "Glamourer",
            Slotted = _ => true,
            Yours = c => Blank(c.Value) ? null : "design",
        },
        CardInfo.Do(CardType.GlamourRevert, "Glamourer Revert", "Revert your appearance", Group) with
        {
            Chip = _ => "Glamourer Revert",
            Needs = _ => "Glamourer",
            Slotted = _ => true,
        },
        CardInfo.Do(CardType.PenumbraMod, "Penumbra Mod", "Enabled, priority, and options", Group) with
        {
            Start = c => { c.Flag = true; c.Number = 0; },
            Gap = c => Blank(c.Option) ? "mod directory" : null,
            Chip = Mod,
            Needs = _ => "Penumbra",
            Slotted = _ => true,
            Yours = c => Blank(c.Option) && Blank(c.Value) ? null : "mod",
        },
        CardInfo.Do(CardType.PenumbraCollection, "Penumbra Collection", "Assign your collection", Group) with
        {
            Gap = c => NeedsValue(c, "collection name"),
            Chip = c => $"Penumbra Collection {Or(c.Value, "name")}",
            Needs = _ => "Penumbra",
            Yours = c => Blank(c.Value) ? null : "collection",
        },
        CardInfo.Do(CardType.PenumbraReset, "Penumbra Reset Temp", "One mod, or all Starflow changes", Group) with
        {
            Chip = c => Blank(c.Option) ? "Penumbra Reset All Temp" : $"Penumbra Reset {Or(c.Value, c.Option)}",
            Needs = _ => "Penumbra",
            Yours = c => Blank(c.Option) && Blank(c.Value) ? null : "mod",
        },
    ];

    private static string Mod(Card c)
    {
        var state = c.Inherit ? "Inherit" : c.Flag ? "On" : "Off";
        return $"Penumbra {(c.Permanent ? "Set" : "Temp")} {Or(c.Value, Or(c.Option, "mod"))} {state} @{c.Number}{(Blank(c.Extra) ? string.Empty : " +options")}";
    }
}
