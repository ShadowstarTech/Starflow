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
            Find = "dungeon trial raid",
            Start = c => c.Value = "in",
            Match = (w, _, v) => Eval.Duty(w, v),
            Chip = c => $"Duty {Or(c.Value, "in")}",
            Now = (w, _) => w.Has("InDuty") ? $"in a duty: {(w.DutyName.Length > 0 ? w.DutyName : w.TerritoryName)}"
                : w.Has("InQueue") || w.Has("DutyReady") ? "in the queue" : "not in a duty",
        },
        CardInfo.When(CardType.Place, "Place", "Town, inn, dungeon, field", Group) with
        {
            Start = c => c.Value = "Town",
            Match = (w, _, v) => w.Places.Contains(v) || w.Has(v),
            Chip = c => $"Place {Spaced(Or(c.Value, "place"))}",
            Now = (w, _) => string.Join(", ", w.Places.OrderBy(s => s).Select(Spaced)) is { Length: > 0 } p ? p : "Overworld",
        },
        CardInfo.When(CardType.Zone, "Zone", "A zone, by name", Group) with
        {
            Find = "id place",
            Match = (w, _, v) => Eval.Zone(w, v),
            Chip = c => $"Zone {Or(c.Value, "name")}",
            Now = (w, _) => $"{w.TerritoryName} (#{w.TerritoryId})",
        },
        CardInfo.When(CardType.Region, "Region", "A region, by name", Group) with
        {
            Match = (w, _, v) => Match.AnyTerm(w.RegionName, v),
            Chip = c => $"Region {Or(c.Value, "name")}",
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
            Match = (w, _, v) => Match.AnyTerm(w.WorldName, v) || Match.AnyTerm(w.HomeWorldName, v),
            Chip = c => $"World {Or(c.Value, "name")}",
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
            Match = (w, _, v) => Match.AnyTerm(w.DataCenterName, v),
            Chip = c => $"Data Center {Or(c.Value, "name")}",
            Now = (w, _) => w.DataCenterName,
            Yours = c => Blank(c.Value) ? null : "data center",
        },
        CardInfo.When(CardType.Weather, "Weather", "The weather right now", Group) with
        {
            Find = "rain id",
            Match = (w, _, v) => Eval.Weather(w, v),
            Chip = c => $"Weather {Or(c.Value, "name")}",
            Now = (w, _) => WeatherNow(w),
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
