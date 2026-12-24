using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Someone's HP in one check. Who is Name@World, or the name alone. Side is me, party, or near.
public readonly record struct Pulse(string Who, string Side, int Hp, int MaxHp);

// What happened: down, raised, or hit. Share is how much of their HP a hit took, in percent.
public sealed record HealthLine(string What, string Side, string Who, int Share, double AgeSec);

// Notices when someone goes down, gets back up, or takes a big hit, by comparing one check with the one before.
// No Dalamud types, so it can be tested. WorldCapture feeds it.
public sealed class HealthWatch
{
    // A smaller hit is not worth remembering.
    public const int LeastHit = 10;
    public const int UsualHit = 30;
    private const int Max = 200;
    // Someone who was out of sight for longer than this starts over, so coming into view is not an event.
    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(2);
    private readonly Dictionary<string, (int Hp, int MaxHp, DateTime At)> seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(DateTime At, string What, string Side, string Who, int Share)> lines = [];

    public void See(IEnumerable<Pulse> now, DateTime at)
    {
        foreach (var p in now)
        {
            if (p.MaxHp <= 0 || p.Who.Length == 0) continue;
            var known = seen.TryGetValue(p.Who, out var was) && at - was.At <= Gap;
            seen[p.Who] = (p.Hp, p.MaxHp, at);
            if (!known) continue;
            if (was.Hp > 0 && p.Hp <= 0) Add("down", 100);
            else if (was.Hp <= 0 && p.Hp > 0) Add("raised", 0);
            // A new maximum is a level sync or a job change, not a hit.
            else if (p.MaxHp == was.MaxHp && (was.Hp - p.Hp) * 100L / p.MaxHp is >= LeastHit and var share) Add("hit", (int)share);

            void Add(string what, int size)
            {
                lines.Add((at, what, p.Side, p.Who, size));
                if (lines.Count > Max) lines.RemoveAt(0);
            }
        }
        foreach (var gone in seen.Where(s => at - s.Value.At > Gap).Select(s => s.Key).ToList()) seen.Remove(gone);
    }

    public List<HealthLine> Recent(DateTime now)
    {
        lines.RemoveAll(l => now - l.At > Keep);
        return lines.ConvertAll(l => new HealthLine(l.What, l.Side, l.Who, l.Share, (now - l.At).TotalSeconds));
    }

    // ---------- the Health Change card: Option is "what|who", names in Extra, the least share of a hit in Value ----------

    public static readonly string[] WhatKeys = ["down", "raised", "hit"];
    public static readonly string[] WhatNames = ["Goes Down", "Gets Back Up", "Takes a Big Hit"];
    public static readonly string[] WhoKeys = ["party-others", "me", "party", "near", "anyone"];
    public static readonly string[] WhoNames = ["Another Party Member", "You", "Anyone in Your Party", "Another Player Nearby", "Anyone"];

    public static int Least(Card card) =>
        int.TryParse((card.Value ?? string.Empty).Trim().TrimStart('>', '=').TrimEnd('%', '+'), out var share) ? Math.Clamp(share, LeastHit, 100) : UsualHit;

    // The newest one that fits, or null.
    public static HealthLine? Newest(World w, Card card)
    {
        var what = People.Pick(card.Option, WhatKeys);
        var who = People.Pick(card.Option, WhoKeys);
        var window = CardTable.Seconds(card);
        return w.Health.Where(l => l.What == what && l.AgeSec <= window && Is(l.Side, who)
                && (string.IsNullOrWhiteSpace(card.Extra) || Eval.Sender(l.Who, card.Extra))
                && (what != "hit" || l.Share >= Least(card)))
            .MinBy(l => l.AgeSec);
    }

    private static bool Is(string side, string who) => who switch
    {
        "me" => side == "me",
        "party" => side is "me" or "party",
        "party-others" => side == "party",
        "near" => side == "near",
        _ => true,
    };

    public static string Chip(Card card)
    {
        var what = People.Pick(card.Option, WhatKeys);
        var who = People.Pick(card.Option, WhoKeys);
        var name = !string.IsNullOrWhiteSpace(card.Extra) ? card.Extra.Trim() : People.Name(WhoKeys, WhoNames, who);
        var does = People.Name(WhatKeys, WhatNames, what);
        if (name == "You") does = does.Replace("Goes", "Go").Replace("Gets", "Get").Replace("Takes", "Take");
        return $"{name} {does}" + (what == "hit" ? $" {Least(card)}%+" : string.Empty);
    }

    public static string Line(HealthLine l) => $"{l.Who.Split('@')[0]} " + l.What switch
    {
        "down" => "went down",
        "raised" => "got back up",
        _ => $"lost {l.Share}% of their HP",
    };
}
