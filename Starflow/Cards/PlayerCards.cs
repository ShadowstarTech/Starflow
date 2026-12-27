using static Starflow.CardTable;

namespace Starflow;

// Do: something to one other player.
internal static class PlayerCards
{
    private const string Group = "People";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.PlayerAction, "Player Action", "Examine, emote, tell, invite, and more", Group) with
        {
            Start = c => { c.Option = "emote"; c.Extra = "targeter"; c.Value = "Wave"; },
            Find = "random",
            Random = c => PlayerActs.Key(c) is "emote" or "tell",
            Gap = PlayerActs.Gap,
            Chip = PlayerActs.Chip,
            BlankOk = true,
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.PlateMark, "Highlight a Player", "A color, icon, or note on a nameplate", Group) with
        {
            Find = "mark nameplate name tag friend staff regular color note",
            Start = c => { c.Option = "who"; c.Detail = "FFD966|"; },
            Gap = PlateCards.Gap,
            Chip = PlateCards.Chip,
            Slotted = _ => true,
            Typed = TypedText.Value | TypedText.Names,
        },
        // Extra holds the names. None means whoever set off the flow.
        CardInfo.Do(CardType.BardMute, "Mute a Bard", "One player's music, only for you", Group) with
        {
            Find = "music performance sound quiet silence volume",
            Chip = c => $"Mute {Or(Names(c), "This Bard")}",
            Slotted = _ => true,
            BlankOk = true,
            Typed = TypedText.Names,
        },
    ];
}
