using System;
using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: where you are.
internal static class WhereCards
{
    private const string Group = "Where";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Duty, "Duty", "In any duty, or one kind", Group) with
        {
            Find = "dungeon trial raid extreme savage ultimate",
            Start = c => c.Value = "in",
            Match = (w, _, v) => Eval.Duty(w, v),
            Chip = c => Or(c.Value, "in").ToLowerInvariant() switch
            {
                "in" => "In a Duty",
                "out" => "Not in a Duty",
                "any" => "In a Duty or the Queue",
                "queue" => "In the Queue",
                _ => Listed("Duty", c, "in", Eval.DutyLabel),
            },
            Now = (w, _) => w.Has("InDuty") ? $"in a duty: {(w.DutyName.Length > 0 ? w.DutyName : w.TerritoryName)}"
                : w.Has("InQueue") || w.Has("DutyReady") ? "in the queue" : "not in a duty",
        },
        CardInfo.When(CardType.Place, "Place", "Town, inn, dungeon, field", Group) with
        {
            Gap = c => NeedsValue(c, "place"),
            Match = (w, _, v) => Eval.Words(v).Any(p => w.Places.Contains(p) || w.Has(p)),
            Chip = c => Listed("Place", c, "place", Spaced),
            Now = (w, _) => string.Join(", ", w.Places.OrderBy(s => s).Select(Spaced)) is { Length: > 0 } p ? p : "Overworld",
        },
        CardInfo.When(CardType.Zone, "Zone", "One zone, or a list of them", Group) with
        {
            Find = "id place",
            Match = (w, _, v) => Eval.Zone(w, v),
            Chip = c => Listed("Zone", c, "name", Eval.ZoneLabel),
            Now = (w, _) => $"{w.TerritoryName} (#{w.TerritoryId})",
        },
        CardInfo.When(CardType.Region, "Region", "A region, by name", Group) with
        {
            Match = (w, _, v) => Match.AnyOf(w.RegionName, v),
            Chip = c => Listed("Region", c, "name"),
            Now = (w, _) => w.RegionName,
        },
        CardInfo.When(CardType.Housing, "Housing Address", "District, ward, plot, room", Group) with
        {
            Start = c => c.Value = "House|Mist|0|0",
            Match = (w, _, v) => AddressSpec.Matches(v, w.Housing),
            Gap = c => !AddressSpec.TryParse(c.Value, out _, out var d, out _, out _, out _, out _) || (d.Length == 0 && !IsAny(c.Value)) ? "district" : null,
            Chip = c => AddressSpec.Label(c.Value),
            Now = (w, _) => w.Housing.Line(),
            Yours = c => Blank(c.Value) || IsAny(c.Value) ? null : "address",
        },
        CardInfo.When(CardType.World, "World", "Current or home world", Group) with
        {
            Match = (w, _, v) => Match.AnyOf(w.WorldName, v) || Match.AnyOf(w.HomeWorldName, v),
            Chip = c => Listed("World", c, "name"),
            Now = (w, _) => w.Account == "visiting" ? $"{w.WorldName} (home {w.HomeWorldName})" : w.WorldName,
            Yours = c => Blank(c.Value) ? null : "world",
        },
        CardInfo.When(CardType.Account, "Home or Visiting", "On your home world, or visiting", Group) with
        {
            Find = "versus current",
            Start = c => c.Value = "home",
            Match = (w, _, v) => v.Equals(w.Account, StringComparison.OrdinalIgnoreCase),
            Chip = c => c.Value.Trim().Equals("visiting", StringComparison.OrdinalIgnoreCase) ? "Visiting Another World" : "On Home World",
            Now = (w, _) => w.Account == "visiting" ? $"visiting {w.WorldName}, home {w.HomeWorldName}" : $"home, {w.WorldName}",
        },
        CardInfo.When(CardType.DataCenter, "Data Center", "A data center, by name", Group) with
        {
            Find = "dc",
            Match = (w, _, v) => Match.AnyOf(w.DataCenterName, v),
            Chip = c => Listed("Data Center", c, "name"),
            Now = (w, _) => w.DataCenterName,
            Yours = c => Blank(c.Value) ? null : "data center",
        },
        CardInfo.When(CardType.Weather, "Weather", "The weather now, or coming up", Group) with
        {
            Find = "rain id forecast soon next",
            Match = Eval.Weather,
            Chip = c => Listed("Weather", c, "name") + (c.Option == Eval.Soon ? $" Within {(c.Number > 0 ? c.Number : Eval.WeatherMinutes)} min" : string.Empty),
            Now = (w, c) => c.Option != Eval.Soon ? WeatherNow(w) : w.WeatherAhead.Count == 0 ? "no forecast here"
                : string.Join(", ", w.WeatherAhead.Take(3).Select(a => $"{a.Weather} in {a.Minutes} min")),
        },
    ];

    private static bool IsAny(string? value) => (value ?? string.Empty).Trim().Equals("any", StringComparison.OrdinalIgnoreCase);

    private static string WeatherNow(World w)
    {
        if (w.Weather.Length == 0) return "unknown here";
        var before = w.WeatherBefore.Length > 0 ? $"was {w.WeatherBefore} · " : string.Empty;
        var next = w.WeatherNext.Length > 0 ? $" · next {w.WeatherNext} in {w.WeatherNextMinutes} min" : string.Empty;
        return $"{before}now {w.Weather}{next}";
    }
}
