using static Starflow.CardTable;

namespace Starflow;

// When: clocks, calendars, and chance.
internal static class TimeCards
{
    private const string Group = "Time";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Schedule, "Schedule", "Always, daily, weekly, or one date", Group) with
        {
            Find = "local time",
            Start = c => c.Value = "daily 18:00-23:00",
            Match = (w, _, v) => Match.Schedule(w.Now, v),
            Gap = c => Match.TryParseSchedule(c.Value, out _) ? null : "schedule",
            Chip = c => Capital(Or(c.Value, "schedule")),
            Now = (w, _) => $"{w.Now:dddd HH:mm}",
        },
        CardInfo.When(CardType.Time, "Clock Range", "Between two times, local or Eorzea", Group) with
        {
            Find = "et hours",
            Start = c => c.Value = "18:00-06:00",
            Match = (w, _, v) => Eval.Time(w, v),
            Chip = c => $"Time {ClockRange.Say(Or(c.Value, "range"))}",
            Now = (w, _) => $"local {w.LocalHour:00}:{w.LocalMinute:00} · Eorzea {w.EorzeaHour:00}:{w.EorzeaMinute:00}",
        },
        CardInfo.When(CardType.Weekday, "Weekday", "Days of the week", Group) with
        {
            Find = "local monday",
            Start = c => c.Value = "sat,sun",
            Match = (w, _, v) => Match.Weekday(w.Now, v),
            Chip = c => $"Day {Or(c.Value, "day")}",
            Now = (w, _) => $"{w.Now:dddd HH:mm}",
        },
        CardInfo.When(CardType.GameTime, "Resets and Events", "Daily reset, ocean fishing, and more", Group) with
        {
            Find = "weekly tuesday leve boat gold saucer fashion report timer jumbo cactpot housing lottery",
            Start = c => (c.Value, c.Option, c.Number) = ("daily", GameTimes.Soon, GameTimes.MinutesUsual),
            Match = (w, c, _) => GameTimes.Matches(c, w.Unix, w.HomeRegion),
            Gap = c => NeedsValue(c, "reset or event"),
            Chip = c => SavedLists.NameOf(c) is { Length: > 0 } list ? list : $"{(Blank(c.Value) ? "Reset or Event" : ValueList.Say(c.Value, false, GameTimes.Label))}"
                + (c.Option == GameTimes.On ? " Now" : $" in {GameTimes.Minutes(c)} min"),
            Now = (w, c) => GameTimes.Now(c, w.Unix, w.HomeRegion),
        },
        CardInfo.When(CardType.Chance, "Chance", "True some of the time, at random", Group) with
        {
            Find = "percent luck dice roll odds sometimes",
            BlankOk = true,
            Start = c => c.Number = 50,
            Match = (w, c, _) => w.Rolled?.Invoke(c) == true,
            Chip = c => $"{Chances.Percent(c)}% Chance" + (c.WaitMs > 0 ? $", Every {Timing.SayMs(c.WaitMs)}" : string.Empty),
            Now = (w, c) => w.Rolled?.Invoke(c) switch { true => "the last roll was a hit", false => "the last roll was a miss", _ => "not rolled yet" },
        },
    ];

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
