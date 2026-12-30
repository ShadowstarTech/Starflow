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
            Chip = c => $"Party {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => PartyNow(w),
        },
        CardInfo.When(CardType.Nearby, "Nearby Count", "How many people are close to you", Heading) with
        {
            Find = "crowd tight space players around",
            Start = c => { c.Value = ">=1"; c.Number = People.RangeUsual; },
            Match = (w, c, v) => People.Count(w, c) is { } count && Match.Nearby(count, v),
            Gap = c => People.Pick(c.Option, People.CenterKeys) == "name" && Blank(c.Extra) ? "player name" : NeedsValue(c, "count"),
            Chip = CrowdChip,
            Now = (w, c) => People.Count(w, c) is { } count ? $"{count} within {CrowdRange(c)} yalms" : "nobody to count around",
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.NearPlayer, "Nearby Player", "Someone close by, and what they're doing", Heading) with
        {
            Find = "bard music dancing people dead ko effect buff debuff status targeting",
            Gap = c => People.Asks(c) is { } asks && Blank(c.Detail) ? asks : null,
            Start = c => { c.Value = ">=1"; c.Option = "music|anyone"; c.Number = 15; },
            BlankOk = true,
            Reactive = true,
            Match = (w, c, _) => People.Matches(w, c),
            About = (w, c) => People.Near(w, c) is { Count: > 0 } near ? near[0].Key : null,
            Chip = NearChip,
            Now = (w, c) => People.Near(w, c) is { Count: > 0 } near ? People.Line(near[0]) + (near.Count > 1 ? $", and {near.Count - 1} more" : string.Empty)
                : w.People.Count == 0 ? "nobody around" : $"none of the {w.People.Count} players around fit",
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.NearbyName, "Nearby Name", "A player by name, within 30 yalms", Heading) with
        {
            Find = "close",
            Match = (w, _, v) => Match.AnyName(w.NearbyNames, v),
            About = (w, c) => w.People.Find(p => Match.AnyName([p.Name, p.Key], c.Value.Trim()))?.Key,
            Chip = c => Listed("Near", c, "name"),
            Now = (w, _) => w.NearbyNames.Count == 0 ? "nobody within 30 yalms" : $"{w.NearbyNames.Count} nearby",
            Yours = c => Blank(c.Value) ? null : "names",
        },
    ];

    private static int CrowdRange(Card c) => People.Range(c, People.Pick(c.Option, People.CenterKeys) == "tight" ? People.TightUsual : People.RangeUsual);

    private static string CrowdChip(Card c)
    {
        var around = People.Pick(c.Option, People.CenterKeys) switch
        {
            "tight" => " in a Tight Group",
            "target" => " Around Your Target",
            "music" => " Around a Musician",
            "name" => $" Around {Or(Names(c), "a Player")}",
            _ => string.Empty,
        };
        return $"Nearby {Capital(NumberRule.Say(Or(c.Value, ">=1")))}{around}" + (c.Number > 0 && CrowdRange(c) != People.RangeUsual ? $", {CrowdRange(c)} yalms" : string.Empty);
    }

    private static string NearChip(Card c)
    {
        var doing = People.Pick(c.Option, People.DoingKeys);
        var names = c.Permanent || Blank(c.Extra) ? People.Pick(c.Option, People.WhoKeys) switch { "friends" => "Friend", "party" => "Party Member", "strangers" => "Stranger", "regulars" => "Regular", _ => "Player" } : Names(c);
        var what = doing switch
        {
            "any" => string.Empty,
            "at-name" => $" Targeting {Or(Names(c, ListField.Detail), "a Named Player")}",
            "effect" => $" with {Or(Names(c, ListField.Detail), "an Effect")}",
            "no-effect" => $" without {Or(Names(c, ListField.Detail), "an Effect")}",
            _ => " " + People.Name(People.DoingKeys, People.DoingNames, doing),
        };
        var count = Blank(c.Value) || c.Value.Trim() == ">=1" ? string.Empty : $" {NumberRule.Say(c.Value)}";
        return $"{names}{what}{count} within {People.Range(c)} yalms";
    }

    private static string PartyNow(World w) =>
        $"{w.PartySize} in party ({w.Group})" + (w.Companions > 0 ? $", plus {w.Companions} companion or pet" : string.Empty) + (w.Has("PartyLeader") ? ", you lead it" : string.Empty);
}
