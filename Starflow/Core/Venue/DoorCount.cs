using System;
using System.Collections.Generic;

namespace Starflow;

// How many came by, and the most at once. It remembers numbers made from names, not the names. No Dalamud types, so it can be tested.
public sealed class DoorCount
{
    public const int RangeUsual = 50;
    // A count that has rested this long belongs to another night.
    private static readonly TimeSpan NightOver = TimeSpan.FromHours(4);

    private readonly HashSet<int> seen = [];
    private DateTime last;

    public int Came => seen.Count;
    public int Most { get; private set; }
    public int Inside { get; private set; }

    public static readonly string[] Keys = ["came", "most", "inside"];
    public static readonly string[] Names = ["Came By Tonight", "Most at Once", "Here Now"];

    public int Of(string? what) => what switch { "most" => Most, "inside" => Inside, _ => Came };

    public void See(IEnumerable<string> people, DateTime now)
    {
        if (now - last > NightOver) Reset();
        last = now;
        Inside = 0;
        foreach (var who in people)
        {
            Inside++;
            seen.Add(string.GetHashCode(who, StringComparison.Ordinal));
        }
        Most = Math.Max(Most, Inside);
    }

    public void Reset()
    {
        seen.Clear();
        (Most, Inside) = (0, 0);
    }

    // The players a Door Count card counts.
    public static IEnumerable<string> At(World w, Card card)
    {
        var range = People.Range(card, RangeUsual);
        foreach (var p in w.People)
        {
            if (p.Far > range || (p.Party && People.Skips(card.Option, "-party")) || (p.Friend && People.Skips(card.Option, "-friends"))) continue;
            yield return p.Key;
        }
    }
}
