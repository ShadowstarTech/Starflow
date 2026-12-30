using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Starflow;

// One player the game has loaded around you. Far is in yalms.
public sealed record Person(string Name, string World, uint Id, Vector3 At, float Far)
{
    public bool Music { get; init; }
    // In an emote that keeps going, such as a dance.
    public bool Looping { get; init; }
    public bool Sitting { get; init; }
    public bool Fighting { get; init; }
    public bool OnMe { get; init; }
    public bool IsTarget { get; init; }
    public bool Friend { get; init; }
    public bool Party { get; init; }
    // On your list in the Venue window.
    public bool Regular { get; init; }
    public bool Away { get; init; }
    public bool RolePlaying { get; init; }
    public int Hp { get; init; }
    public int MaxHp { get; init; }
    public bool Down => MaxHp > 0 && Hp <= 0;
    // Buffs and debuffs, and the player they have targeted. Only read when a card asks, and not in PvP.
    public IReadOnlyList<string>? Effects { get; init; }
    public string Targets { get; init; } = string.Empty;

    public string Key => World.Length == 0 ? Name : Name + "@" + World;
}

// Who is around you, how close, and what they are doing. No Dalamud types, so it can be tested.
public static class People
{
    public const int RangeUsual = 30;
    public const int RangeMax = 50;
    public const int TightUsual = 5;

    // Nearby Player: Option is "what|who".
    public static readonly string[] DoingKeys = ["any", "music", "dance", "sit", "on-me", "at-name", "combat", "away", "rp", "down", "effect", "no-effect"];
    public static readonly string[] DoingNames = ["Anything", "Playing Music", "Dancing or in a Looping Emote", "Sitting or Dozing", "Targeting You", "Targeting a Named Player", "In Combat", "Away from Keyboard", "Role-Playing", "Knocked Out", "With an Effect", "Without an Effect"];
    public static readonly string[] WhoKeys = ["anyone", "friends", "party", "strangers", "regulars"];
    public static readonly string[] WhoNames = ["Anyone", "Friends", "Party Members", "Not a Friend or Party Member", "Your Regulars"];

    // Nearby Count: Option is where the circle is, then who to leave out.
    public static readonly string[] CenterKeys = ["me", "tight", "target", "music", "name"];
    public static readonly string[] CenterNames = ["Around You", "The Tightest Group in Sight", "Around Your Target", "Around the Nearest Musician", "Around a Named Player"];
    public static readonly string[] SkipKeys = ["-party", "-friends", "-away"];
    public static readonly string[] SkipNames = ["Leave Out Your Party", "Leave Out Friends", "Leave Out Anyone Away"];

    public static string Pick(string? option, string[] keys)
    {
        var words = (option ?? string.Empty).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return Array.Find(keys, k => words.Contains(k, StringComparer.OrdinalIgnoreCase)) ?? keys[0];
    }

    public static bool Skips(string? option, string key) =>
        (option ?? string.Empty).Split('|', StringSplitOptions.TrimEntries).Contains(key, StringComparer.OrdinalIgnoreCase);

    public static string Name(string[] keys, string[] names, string key) => names[Math.Max(0, Array.IndexOf(keys, key))];

    public static int Range(Card card, int usual = RangeUsual) => Math.Clamp(card.Number <= 0 ? usual : card.Number, 1, RangeMax);

    // A flow that is already on gets a little more room, so someone standing on the line does not flicker it. Which way
    // the room goes depends on what keeps the card true: "at least 5" wants a wider circle, "empty" or Not a smaller one.
    public static float Reach(World w, int range, Card card, string? count = null)
    {
        if (!w.Loose) return range;
        var way = Way(count) * (card.Not ? -1 : 1);
        return Math.Max(0.5f, range + way * Math.Min(Math.Max(2f, range * 0.15f), range * 0.5f));
    }

    private static int Way(string? count)
    {
        var text = (count ?? string.Empty).Trim().ToLowerInvariant();
        if (text.Length == 0 || text.StartsWith('>') || text is "crowded" or "packed") return 1;
        return text.StartsWith('<') || text is "empty" or "0" or "=0" ? -1 : 0;
    }

    // ---------- Nearby Player ----------

    // What Detail has to say, or null when this pick needs nothing more.
    public static string? Asks(Card card) => card.Type != CardType.NearPlayer ? null : Pick(card.Option, DoingKeys) switch
    {
        "at-name" => "name they are targeting",
        "effect" or "no-effect" => "effect name",
        _ => null,
    };

    // Whether any flow wants to know effects and targets, which take longer to read.
    public static bool AnyAsks(IEnumerable<FlowItem> flows) => flows.Any(f => f.Cards.Exists(c => Asks(c) is not null));

    public static List<Person> Near(World w, Card card)
    {
        var doing = Pick(card.Option, DoingKeys);
        var who = Pick(card.Option, WhoKeys);
        var reach = Reach(w, Range(card), card, card.Value);
        return w.People.FindAll(p => p.Far <= reach && Does(p, doing, card.Detail) && Is(p, who) && Named(p, card)).OrderBy(p => p.Far).ToList();
    }

    public static bool Matches(World w, Card card) => Match.Number(Near(w, card).Count, string.IsNullOrWhiteSpace(card.Value) ? ">=1" : card.Value);

    // Names in Extra. Permanent turns them into the ones to leave out.
    private static bool Named(Person p, Card card) =>
        string.IsNullOrWhiteSpace(card.Extra) || Match.AnyName([p.Name, p.Key], card.Extra) != card.Permanent;

    // Unknown effects are neither a yes nor a no.
    private static bool Does(Person p, string doing, string? detail) => doing switch
    {
        "at-name" => p.Targets.Length > 0 && Match.AnyName([p.Targets.Split('@')[0], p.Targets], detail ?? string.Empty),
        "effect" => p.Effects is { } on && Eval.HasEffect(on, detail ?? string.Empty),
        "no-effect" => p.Effects is { } on && !string.IsNullOrWhiteSpace(detail) && !Eval.HasEffect(on, detail),
        "music" => p.Music,
        "dance" => p.Looping,
        "sit" => p.Sitting,
        "on-me" => p.OnMe,
        "combat" => p.Fighting,
        "away" => p.Away,
        "rp" => p.RolePlaying,
        "down" => p.Down,
        _ => true,
    };

    private static bool Is(Person p, string who) => who switch
    {
        "friends" => p.Friend,
        "party" => p.Party,
        "strangers" => !p.Friend && !p.Party,
        "regulars" => p.Regular,
        _ => true,
    };

    // ---------- Nearby Count ----------

    // How many are in the circle, or null when there is nobody to draw it around. You are not counted.
    public static int? Count(World w, Card card)
    {
        var center = Pick(card.Option, CenterKeys);
        var range = Range(card, center == "tight" ? TightUsual : RangeUsual);
        var skips = SkipKeys.Any(k => Skips(card.Option, k));
        if (center == "me" && range == RangeUsual && !skips && !w.Loose) return w.Nearby;

        var all = w.People.FindAll(p => !(p.Party && Skips(card.Option, "-party")) && !(p.Friend && Skips(card.Option, "-friends")) && !(p.Away && Skips(card.Option, "-away")));
        var reach = Reach(w, range, card, card.Value);
        switch (center)
        {
            case "tight": return Tightest(all, reach);
            case "target": return w.TargetAt is { } at ? Around(all.FindAll(p => !p.IsTarget), at, reach) : null;
            case "music": return Circle(w.People.Where(p => p.Music));
            case "name": return string.IsNullOrWhiteSpace(card.Extra) ? null : Circle(w.People.Where(p => Match.AnyName([p.Name, p.Key], card.Extra)));
            default: return all.Count(p => p.Far <= reach);
        }

        int? Circle(IEnumerable<Person> middle) =>
            middle.MinBy(p => p.Far) is { } p ? Around(all.FindAll(o => o.Id != p.Id), p.At, reach) : null;
    }

    private static int Around(List<Person> people, Vector3 at, float reach) => people.Count(p => Vector3.DistanceSquared(p.At, at) <= reach * reach);

    // The most people standing this close to any one of them, that one included.
    public static int Tightest(List<Person> people, float reach)
    {
        var most = 0;
        foreach (var p in people) most = Math.Max(most, Around(people, p.At, reach));
        return most;
    }

    public static string Line(Person p)
    {
        var doing = p.Down ? ", knocked out" : p.Music ? ", playing music" : p.Looping ? ", in a looping emote" : p.Sitting ? ", sitting" : p.Away ? ", away" : string.Empty;
        return $"{p.Name} at {p.Far:0} yalms{doing}{(p.OnMe ? ", targeting you" : string.Empty)}";
    }
}
