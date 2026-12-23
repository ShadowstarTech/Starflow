using static Starflow.CardTable;

namespace Starflow;

// When: your party and the players around you.
internal static class PeopleCards
{
    private const string Heading = "People";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Group, "Party Size", "Solo, light, full, alliance, or a count", Heading) with
        {
            Start = c => c.Value = "full",
            Match = (w, _, v) => Match.Group(w.Group, v),
            Chip = c => $"Party {Or(c.Value, "size")}",
            Now = (w, _) => PartyNow(w),
        },
        // Party size with a count. The Party Size card turns into this one when you pick Custom Count.
        CardInfo.When(CardType.Party, "Party Size", "A count of party members", Heading) with
        {
            Unlisted = true,
            Start = c => c.Value = ">=1",
            Match = (w, c, v) => Match.Number(w.PartySize + (c.Option == "pets" ? w.Companions : 0), v),
            Chip = c => $"Party {Or(c.Value, ">=1")}",
            Now = (w, _) => PartyNow(w),
        },
        CardInfo.When(CardType.Nearby, "Nearby Count", "Players within 30 yalms", Heading) with
        {
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Nearby(w.Nearby, v),
            Chip = c => $"Nearby {Or(c.Value, ">=1")}",
            Now = (w, _) => $"{w.Nearby} players within 30 yalms",
        },
        CardInfo.When(CardType.NearbyName, "Nearby Name", "A player name within 30 yalms", Heading) with
        {
            Match = (w, _, v) => Match.AnyName(w.NearbyNames, v),
            Chip = c => $"Near {Or(c.Value, "name")}",
            Now = (w, _) => w.NearbyNames.Count == 0 ? "nobody within 30 yalms" : $"{w.NearbyNames.Count} nearby",
            Yours = c => Blank(c.Value) ? null : "names",
        },
    ];

    private static string PartyNow(World w) =>
        $"{w.PartySize} in party ({w.Group})" + (w.Companions > 0 ? $", plus {w.Companions} companion or pet" : string.Empty) + (w.Has("PartyLeader") ? ", you lead it" : string.Empty);
}
