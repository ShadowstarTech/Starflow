using static Starflow.CardTable;

namespace Starflow;

// When: retainers, allowances, and other counters the game keeps for you.
internal static class DailyCards
{
    private const string Group = "Time";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Dailies, "Dailies and Retainers", "Ventures, roulettes, leves, and more", Group) with
        {
            Find = "weekly allowance tomestone cap map treasure seals mgp beast tribe allied custom delivery wondrous tails reminder",
            Start = c => (c.Option, c.Value) = (Dailies.Retainers, Dailies.All[0].Usual),
            Match = Dailies.Matches,
            Gap = c => Dailies.Of(c).Key == Dailies.Roulettes && Blank(c.Extra) ? "roulette" : NeedsValue(c, "number"),
            Chip = c => $"{Dailies.Of(c).Label}: {NumberRule.Say(c.Value)}",
            Now = Dailies.Now,
        },
    ];
}
