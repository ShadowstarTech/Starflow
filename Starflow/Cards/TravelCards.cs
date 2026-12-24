using static Starflow.CardTable;

namespace Starflow;

// Do: going places, and leaving the game.
internal static class TravelCards
{
    private const string Group = "Travel and Session";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Lifestream, "Lifestream Travel", "Home, FC, inn, a world, an aetheryte", Group) with
        {
            Find = "apartment teleport",
            Start = c => c.Value = "home",
            Gap = c => NeedsValue(c, "destination"),
            Chip = c => $"Travel {Or(c.Value, "home")}",
            Needs = _ => "Lifestream",
            Yours = c => Blank(c.Value) || PublishForm.IsPlainTravel(c.Value) ? null : "destination",
        },
        CardInfo.Do(CardType.Logout, "Log Out", "Asks first, unless you turn that off", Group) with
        {
            Find = "prompt exit",
            Start = c => c.Flag = true,
            Chip = c => c.Flag ? "Log Out (Prompts)" : "Log Out",
        },
        CardInfo.Do(CardType.CloseGame, "Close Game", "Asks first, unless you turn that off", Group) with
        {
            Find = "prompt exit quit",
            Start = c => c.Flag = true,
            Chip = c => c.Flag ? "Close Game (Prompts)" : "Close Game",
        },
    ];
}
