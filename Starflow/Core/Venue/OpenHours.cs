using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One opening: the days it starts on, and from when to when, in minutes since midnight. Your local time.
[Serializable]
public sealed class OpenTime
{
    // One bit for each day, Sunday first.
    public int Days { get; set; }
    public int From { get; set; } = 20 * 60;
    public int To { get; set; } = 23 * 60;

    public bool On(DayOfWeek day) => (Days >> (int)day & 1) == 1;
    public void Set(DayOfWeek day, bool on) => Days = on ? Days | 1 << (int)day : Days & ~(1 << (int)day);
}

// Open, opening soon, closing soon, or closed. No Dalamud types, so it can be tested.
public static class OpenHours
{
    public const string Open = "open", Soon = "soon", Closing = "closing", Closed = "closed";
    public static readonly string[] Keys = [Open, Soon, Closing, Closed];
    public static readonly string[] Names = ["Open", "Opening Soon", "Closing Soon", "Closed"];
    public const int SoonUsual = 30, SoonMost = 720;

    public static int Minutes(Card card) => card.Number <= 0 ? SoonUsual : Math.Min(card.Number, SoonMost);

    // Every opening from yesterday to a week from now, in order. Ones that run into each other are one.
    private static List<(DateTime Start, DateTime End)> Spans(IEnumerable<OpenTime> hours, DateTime now)
    {
        var all = new List<(DateTime Start, DateTime End)>();
        foreach (var time in hours)
        {
            for (var d = -1; d <= 7; d++)
            {
                var day = now.Date.AddDays(d);
                if (!time.On(day.DayOfWeek)) continue;
                all.Add((day.AddMinutes(time.From), day.AddMinutes(time.To + (time.To <= time.From ? 1440 : 0))));
            }
        }
        var joined = new List<(DateTime Start, DateTime End)>();
        foreach (var span in all.OrderBy(s => s.Start))
        {
            if (joined.Count > 0 && span.Start <= joined[^1].End) joined[^1] = (joined[^1].Start, span.End > joined[^1].End ? span.End : joined[^1].End);
            else joined.Add(span);
        }
        return joined;
    }

    public static (DateTime Start, DateTime End)? Now(IEnumerable<OpenTime> hours, DateTime now) =>
        Spans(hours, now).Where(s => s.Start <= now && now < s.End).Select(s => ((DateTime, DateTime)?)s).FirstOrDefault();

    public static DateTime? Next(IEnumerable<OpenTime> hours, DateTime now) => Spans(hours, now).Where(s => s.Start > now).Select(s => (DateTime?)s.Start).FirstOrDefault();

    // With no hours set, none of them is true.
    public static bool Is(IReadOnlyList<OpenTime> hours, DateTime now, string? what, int minutes)
    {
        if (!hours.Any(h => h.Days != 0)) return false;
        var open = Now(hours, now);
        return what switch
        {
            Soon => open is null && Next(hours, now) is { } next && next - now <= TimeSpan.FromMinutes(minutes),
            Closing => open is { } o && o.End - now <= TimeSpan.FromMinutes(minutes),
            Closed => open is null,
            _ => open is not null,
        };
    }

    // "Open until 23:00", or "Opens Tue 20:00". Blank without hours.
    public static string Say(IReadOnlyList<OpenTime> hours, DateTime now)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (Now(hours, now) is { } open) return "Open until " + open.End.ToString("HH:mm", culture);
        return Next(hours, now) is { } next ? "Opens " + (next.Date == now.Date ? "today " : next.ToString("ddd ", culture)) + next.ToString("HH:mm", culture) : string.Empty;
    }
}
