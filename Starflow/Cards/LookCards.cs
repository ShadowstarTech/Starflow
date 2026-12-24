using static Starflow.CardTable;

namespace Starflow;

// Do: outfits, mods, and Moodles, through Glamourer, Penumbra, and Moodles.
internal static class LookCards
{
    private const string Group = "Looks";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Glamour, "Glamourer Design", "Put on one of your designs", Group) with
        {
            Find = "apply glamour outfit look",
            Gap = c => NeedsValue(c, "design"),
            Chip = c => $"Glamour {Or(c.Value, "design")}",
            Needs = _ => "Glamourer",
            Slotted = _ => true,
            Yours = c => Blank(c.Value) ? null : "design",
        },
        CardInfo.Do(CardType.GlamourRevert, "Glamourer Revert", "Go back to your normal look", Group) with
        {
            Find = "appearance undo",
            Chip = _ => "Glamourer Revert",
            Needs = _ => "Glamourer",
            Slotted = _ => true,
        },
        CardInfo.Do(CardType.Minion, "Minion", "Summon one, or a random one", Group) with
        {
            Find = "send away dismiss pet",
            Start = c => c.Option = "random",
            BlankOk = true,
            Gap = c => c.Option == "summon" ? NeedsValue(c, "minion") : null,
            Chip = c => c.Option switch { "summon" => $"Minion {Or(c.Value, "name")}", "dismiss" => "Send Minion Away", _ => Blank(c.Value) ? "Random Minion" : "Random Minion from a List" },
            Slotted = _ => true,
        },
        CardInfo.Do(CardType.PenumbraMod, "Penumbra Mod", "Turn a mod on or off, or set its options", Group) with
        {
            Find = "enabled priority",
            Start = c => { c.Flag = true; c.Number = 0; },
            Gap = c => Blank(c.Option) ? "mod directory" : null,
            Chip = Mod,
            Needs = _ => "Penumbra",
            Slotted = _ => true,
            Yours = c => Blank(c.Option) && Blank(c.Value) ? null : "mod",
        },
        CardInfo.Do(CardType.PenumbraCollection, "Penumbra Collection", "Switch your collection", Group) with
        {
            Find = "assign",
            Lasts = true,
            Gap = c => NeedsValue(c, "collection name"),
            Chip = c => $"Penumbra Collection {Or(c.Value, "name")}",
            Needs = _ => "Penumbra",
            Yours = c => Blank(c.Value) ? null : "collection",
        },
        CardInfo.Do(CardType.PenumbraReset, "Penumbra Reset", "Undo Starflow's mod changes", Group) with
        {
            Find = "temp temporary all one mod",
            Chip = c => Blank(c.Option) ? "Penumbra Reset All Temp" : $"Penumbra Reset {Or(c.Value, c.Option)}",
            Needs = _ => "Penumbra",
            Yours = c => Blank(c.Option) && Blank(c.Value) ? null : "mod",
        },
        CardInfo.Do(CardType.Moodle, "Moodle", "Put one on, take it off, or use a preset", Group) with
        {
            Find = "moodles plugin status",
            Lasts = true,
            Start = c => { c.Option = Moodles.PutOn; c.Flag = false; },
            Gap = c => c.Option == Moodles.ClearAll ? null : NeedsValue(c, c.Option == Moodles.Preset ? "preset" : "Moodle"),
            Chip = c => c.Option switch
            {
                Moodles.TakeOff => $"Moodle Off {Or(c.Value, "name")}",
                Moodles.Preset => $"Moodle Preset {Or(c.Value, "name")}",
                Moodles.ClearAll => "Moodles All Off",
                _ => $"Moodle {Or(c.Value, "name")}",
            },
            Needs = _ => "Moodles",
            Slotted = c => c.Option is Moodles.PutOn or Moodles.TakeOff,
            Yours = c => Blank(c.Value) && Blank(c.Extra) || PublishForm.IsOnlyTokens(c.Value) ? null : "Moodle",
        },
        CardInfo.Do(CardType.MoodleKeep, "Moodles Savestate", "Remembers your Moodle and puts it back", Group) with
        {
            Find = "login zone change save",
            Start = c => c.Value = "moodles",
            Gap = c => Moodles.Group(c.Extra).Count == 0 ? "Moodle" : SavedValues.Clean(c.Value).Length == 0 ? "name to save as" : null,
            Chip = c => $"Keep Moodles {Or(SavedValues.Clean(c.Value), "name")}",
            Needs = _ => "Moodles",
            Yours = c => Moodles.Group(c.Extra).Count == 0 ? null : "Moodles",
        },
    ];

    private static string Mod(Card c)
    {
        var state = c.Inherit ? "Inherit" : c.Flag ? "On" : "Off";
        return $"Penumbra {(c.Permanent ? "Set" : "Temp")} {Or(c.Value, Or(c.Option, "mod"))} {state} @{c.Number}{(Blank(c.Extra) ? string.Empty : " +options")}";
    }
}
