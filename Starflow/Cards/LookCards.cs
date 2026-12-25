using static Starflow.CardTable;

namespace Starflow;

// Do: gear sets, and outfits, mods, and Moodles through Glamourer, Penumbra, and Moodles.
internal static class LookCards
{
    private const string Group = "Looks";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.GearSet, "Gear Set", "Change to one of your gear sets", Group) with
        {
            Find = "job class equip armor weapon random",
            Random = _ => true,
            Gap = c => NeedsValue(c, "gear set"),
            Chip = c => $"Gear Set {Or(c.Value, "?")}",
            Slotted = _ => true,
            Yours = c => Blank(c.Value) ? null : "gear set",
        },
        CardInfo.Do(CardType.Glamour, "Glamourer Design", "Put on one of your designs", Group) with
        {
            Find = "apply glamour outfit look random",
            Random = _ => true,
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
        Owned(CardType.Minion, "Minion", "Summon one, or a random one", "send away dismiss pet", "minion", "Send Minion Away"),
        Owned(CardType.MountUse, "Mount", "Get on one, or a random one", "ride summon dismount dismiss get off", "mount", "Get Off Your Mount"),
        Owned(CardType.AccessoryUse, "Fashion Accessory", "Bring out one, or a random one", "parasol umbrella wings summon put away dismiss ornament", "fashion accessory", "Put Accessory Away"),
        CardInfo.Do(CardType.Title, "Custom Title", "A title over your name, in your colors", Group) with
        {
            Find = "honorific nameplate prefix glow random",
            Random = _ => true,
            Start = c => { c.Option = Titles.Own; c.Flag = true; },
            Gap = c => NeedsValue(c, "title"),
            Chip = c => $"Title 《{Or(c.Value, "text")}》" + (Titles.ByHonorific(c) ? " in Honorific" : string.Empty),
            Needs = c => Titles.ByHonorific(c) ? "Honorific" : null,
            Slotted = _ => true,
            Typed = TypedText.Value,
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
            Start = c => c.Back = true,
            CanGoBack = _ => true,
            Slotted = c => c.Back,
            OnceToo = _ => true,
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
            Find = "moodles plugin status random",
            Random = c => c.Option is Moodles.PutOn or Moodles.Preset,
            Lasts = true,
            CanGoBack = c => c.Option is Moodles.Preset or Moodles.ClearAll,
            OnceToo = c => c.Option is Moodles.Preset or Moodles.ClearAll,
            Start = c => { c.Option = Moodles.PutOn; c.Flag = false; c.Back = true; },
            Gap = c => c.Option == Moodles.ClearAll ? null : NeedsValue(c, c.Option == Moodles.Preset ? "preset" : "Moodle"),
            Chip = c => c.Option switch
            {
                Moodles.TakeOff => $"Moodle Off {Or(c.Value, "name")}",
                Moodles.Preset => $"Moodle Preset {Or(c.Value, "name")}",
                Moodles.ClearAll => "Moodles All Off",
                _ => $"Moodle {Or(c.Value, "name")}",
            },
            Needs = _ => "Moodles",
            Slotted = c => c.Option is Moodles.PutOn or Moodles.TakeOff || c.Back,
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

    // One you own and bring out: the same card for each kind.
    private static CardInfo Owned(string type, string label, string hint, string find, string what, string away) => CardInfo.Do(type, label, hint, Group) with
    {
        Find = find,
        Start = c => c.Option = OwnedPick.Random,
        BlankOk = true,
        Gap = c => c.Option == OwnedPick.Summon ? NeedsValue(c, what) : null,
        Chip = c => c.Option switch
        {
            OwnedPick.Summon => $"{label} {Or(c.Value, "name")}",
            OwnedPick.Dismiss => away,
            _ => $"Random {label}" + (SavedLists.NameOf(c) is { Length: > 0 } list ? $" from {list}" : Blank(c.Value) ? string.Empty : " from a List"),
        },
        Slotted = _ => true,
    };

    private static string Mod(Card c)
    {
        var state = c.Inherit ? "Inherit" : c.Flag ? "On" : "Off";
        return $"Penumbra {(c.Permanent ? "Set" : "Temp")} {Or(c.Value, Or(c.Option, "mod"))} {state} @{c.Number}{(Blank(c.Extra) ? string.Empty : " +options")}";
    }
}
