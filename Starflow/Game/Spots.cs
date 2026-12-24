using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Starflow;

// Something with a name that the game has loaded around you: an aetheryte, a door, a summoning bell, an NPC.
public sealed record Thing(string Name, string Kind, float Far);

// A fishing hole. Edge is how far you are from its circle, 0 inside it.
public sealed record FishingHole(string Name, float Edge, float Radius);

// Being close to a place or a thing. No Dalamud types, so it can be tested.
public static class Spots
{
    public const int SpotUsual = 5;
    public const int ThingUsual = 6;
    public const int RangeMax = 100;

    public static readonly string[] KindKeys = ["any", "npc", "aetheryte", "object", "furniture", "gathering", "treasure", "minion"];
    public static readonly string[] KindNames = ["Anything", "An NPC", "An Aetheryte", "A Door, Bell, Board, or Other Object", "Housing Furniture or a Garden", "A Gathering Point", "A Treasure Coffer", "A Minion"];

    public static int Range(Card card, int usual) => Math.Clamp(card.Number <= 0 ? usual : card.Number, 1, RangeMax);

    // ---------- My Spot: Option is zone|x|y|z, Extra is the house it is in or around ----------

    public static void Save(Card card, World w)
    {
        card.Option = string.Create(CultureInfo.InvariantCulture, $"{w.TerritoryId}|{w.At.X:0.0}|{w.At.Y:0.0}|{w.At.Z:0.0}");
        card.Extra = Home(w);
    }

    public static bool TryRead(string? text, out uint zone, out Vector3 at)
    {
        zone = 0;
        at = default;
        var parts = (text ?? string.Empty).Split('|');
        if (parts.Length != 4 || !uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out zone) || zone == 0) return false;
        var n = new float[3];
        for (var i = 0; i < 3; i++)
        {
            if (!float.TryParse(parts[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || !float.IsFinite(n[i])) return false;
        }
        at = new Vector3(n[0], n[1], n[2]);
        return true;
    }

    // Every ward and every house of a size shares one map, so a housing spot also remembers which one it is in.
    // Outdoors the plot changes as you walk, so only the ward counts there.
    public static string Home(World w) =>
        !w.Housing.InWard ? string.Empty : w.Places.Contains("Indoor") ? w.Housing.Line() : $"{w.Housing.District} W{w.Housing.Ward}";

    // How far away the spot is, or null from another zone or house.
    public static float? Far(World w, Card card) =>
        TryRead(card.Option, out var zone, out var at) && zone == w.TerritoryId && (card.Extra ?? string.Empty) == Home(w) ? Vector3.Distance(w.At, at) : null;

    public static bool AtSpot(World w, Card card) => Far(w, card) is { } far && far <= People.Reach(w, Range(card, SpotUsual), card);

    // ---------- Near Something ----------

    public static List<Thing> Near(World w, Card card)
    {
        var kind = People.Pick(card.Option, KindKeys);
        var reach = People.Reach(w, Range(card, ThingUsual), card);
        return w.Things.Where(t => t.Far <= reach && (kind == "any" || t.Kind == kind) && (string.IsNullOrWhiteSpace(card.Value) || Match.AnyTerm(t.Name, card.Value)))
            .OrderBy(t => t.Far).ToList();
    }

    // ---------- Near Fishing ----------

    // Number is how far outside the circle still counts.
    public static FishingHole? Fishing(World w, Card card)
    {
        var reach = Math.Clamp(card.Number, 0, RangeMax) + (!w.Loose ? 0f : card.Not ? -4f : 4f);
        return w.FishingHoles.Where(h => h.Edge <= reach && (string.IsNullOrWhiteSpace(card.Value) || Match.AnyTerm(h.Name, card.Value))).MinBy(h => h.Edge);
    }

    // The game keeps a hole as a circle on the zone's map picture, 2048 across with the middle at 1024.
    public static Vector2 OnMap(int x, int z, float sizeFactor, float offsetX, float offsetY)
    {
        var scale = sizeFactor <= 0 ? 1f : sizeFactor / 100f;
        return new Vector2((x - 1024f) / scale - offsetX, (z - 1024f) / scale - offsetY);
    }

    public static bool InArea(World w, string value) =>
        (w.Area.Length > 0 && Match.AnyTerm(w.Area, value)) || (w.SubArea.Length > 0 && Match.AnyTerm(w.SubArea, value));
}
