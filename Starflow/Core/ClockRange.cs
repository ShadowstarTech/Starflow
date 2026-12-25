using System;

namespace Starflow;

// "18:00-06:00", or "et 17:00-22:00" for the Eorzea clock, as something you pick instead of type. Minutes since midnight.
// No Dalamud types, so it can be tested.
public sealed record ClockRange(int From, int To, bool Eorzea = false)
{
    public static ClockRange? Parse(string? text)
    {
        var rest = (text ?? string.Empty).Trim();
        var eorzea = rest.StartsWith("et ", StringComparison.OrdinalIgnoreCase);
        return Match.TryRange(eorzea ? rest[3..] : rest, out var from, out var to) ? new(from, to, eorzea) : null;
    }

    public string Write() => $"{(Eorzea ? "et " : string.Empty)}{Time(From)}-{Time(To)}";

    // Midnight at the end of a day and at the start of one read the same.
    public static string Time(int minutes) => $"{minutes / 60 % 24:00}:{minutes % 60:00}";

    // For the card.
    public static string Say(string? text) =>
        Parse(text) is not { } r ? (text ?? string.Empty).Trim() : $"{Time(r.From)} to {Time(r.To)}{(r.Eorzea ? " Eorzea" : string.Empty)}";
}
