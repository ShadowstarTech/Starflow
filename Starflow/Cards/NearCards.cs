using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: close to a place or a thing.
internal static class NearCards
{
    private const string Group = "Where";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Spot, "My Spot", "Close to a spot you saved: a garden, a door, a pier", Group) with
        {
            BlankOk = true,
            Reactive = true,
            Match = (w, c, _) => Spots.AtSpot(w, c),
            Gap = c => Spots.TryRead(c.Option, out _, out _) ? null : "saved spot",
            Chip = c => $"At {Or(c.Value, "My Spot")}",
            Now = (w, c) => !Spots.TryRead(c.Option, out _, out _) ? "no spot saved yet"
                : Spots.Far(w, c) is { } far ? $"{far:0.0} yalms away" : c.Extra.Length > 0 && w.Housing.InWard ? "in another ward or house" : "in another zone",
            Yours = c => Blank(c.Extra) ? null : "spot",
            Typed = TypedText.Value,
        },
        CardInfo.When(CardType.Area, "Area", "A named part of the zone: a camp, a farm, a landmark", Group) with
        {
            Match = (w, _, v) => Spots.InArea(w, v),
            Chip = c => $"Area {Or(c.Value, "name")}",
            Now = (w, _) => w.Area.Length + w.SubArea.Length == 0 ? "no named area here" : string.Join(", ", new[] { w.Area, w.SubArea }.Where(a => a.Length > 0)),
        },
        CardInfo.When(CardType.NearThing, "Near Something", "An aetheryte, door, bell, NPC, and more", Group) with
        {
            Start = c => { c.Option = "aetheryte"; c.Number = Spots.ThingUsual; },
            BlankOk = true,
            Reactive = true,
            Match = (w, c, _) => Spots.Near(w, c).Count > 0,
            Chip = c => $"Near {Or(c.Value, People.Name(Spots.KindKeys, Spots.KindNames, People.Pick(c.Option, Spots.KindKeys)))}, {Spots.Range(c, Spots.ThingUsual)} yalms",
            Now = (w, c) => Spots.Near(w, c) is { Count: > 0 } near ? $"{near[0].Name} at {near[0].Far:0.0} yalms" : w.Things.MinBy(t => t.Far) is { } t ? $"closest is {t.Name} at {t.Far:0.0} yalms" : "nothing with a name around",
        },
        CardInfo.When(CardType.FishingHole, "Near Fishing", "At or near a fishing hole", Group) with
        {
            Start = c => c.Number = 0,
            BlankOk = true,
            Reactive = true,
            Match = (w, c, _) => Spots.Fishing(w, c) is not null,
            Chip = c => $"Fishing Hole{(Blank(c.Value) ? string.Empty : " " + c.Value.Trim())}",
            Now = (w, _) => w.FishingHoles.MinBy(h => h.Edge) is { } h ? h.Edge <= 0 ? $"at {h.Name}" : $"{h.Name} is about {h.Edge:0} yalms away" : "no fishing holes in this zone",
        },
    ];
}
