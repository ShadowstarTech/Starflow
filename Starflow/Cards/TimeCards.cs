using static Starflow.CardTable;

namespace Starflow;

// When: clocks and calendars.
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
            Chip = c => $"Time {Or(c.Value, "range")}",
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
    ];

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
