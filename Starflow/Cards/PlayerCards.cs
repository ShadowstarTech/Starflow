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
            Gap = PlayerActs.Gap,
            Chip = PlayerActs.Chip,
            BlankOk = true,
            Typed = TypedText.Value,
        },
    ];
}
