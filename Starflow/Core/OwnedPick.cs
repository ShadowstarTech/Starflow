using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Which minion, mount, or fashion accessory a card means. Option is random, summon, or dismiss, and Value is a name, or
// a list to pick from. No Dalamud types, so it can be tested.
public static class OwnedPick
{
    public const string Random = "random", Summon = "summon", Dismiss = "dismiss";
    public static readonly string[] Keys = [Random, Summon, Dismiss];

    // The one to bring out, or null with the reason. Blank picks from all of yours, and not the one that is out.
    public static (uint Id, string Name)? Choose(IReadOnlyList<(uint Id, string Name)> owned, Card card, uint now, string what, Func<int, int> roll, out string error)
    {
        error = string.Empty;
        var words = (card.Value ?? string.Empty).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var pool = words.Length == 0 ? owned.ToList() : words.SelectMany(word => Named(owned, word)).DistinctBy(m => m.Id).ToList();
        if (pool.Count == 0)
        {
            error = words.Length == 0 ? $"You have no {what} yet." : $"You have no {what} called {card.Value!.Trim()}.";
            return null;
        }
        if (card.Option == Summon) return pool[0];
        if (pool.Count > 1) pool.RemoveAll(m => m.Id == now);
        return pool[roll(pool.Count)];
    }

    private static List<(uint Id, string Name)> Named(IReadOnlyList<(uint Id, string Name)> owned, string word) =>
        owned.Where(m => m.Name.Equals(word, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } exact ? exact
            : owned.Where(m => m.Name.Contains(word, StringComparison.OrdinalIgnoreCase)).ToList();
}

// Changing one that has to be put away before the next can come out, one step at a time. Each step is tried once or
// twice, and it gives up after a few seconds, so it does not keep at it while you do something else.
public sealed class OwnedSwap(uint goal, TimeSpan start, int awayTries)
{
    public enum Next { Wait, PutAway, BringOut, Done, GaveUp }

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(2);
    private TimeSpan? asked;

    public uint Goal => goal;
    public int Tries { get; private set; }

    // now: what is out, or 0. ready: whether the game takes the next one at this moment.
    public Next Step(uint now, bool ready, TimeSpan clock)
    {
        if (now == goal) return Next.Done;
        if (clock - start > Limit) return Next.GaveUp;
        if (now == 0) return ready ? Next.BringOut : Next.Wait;
        if (Tries >= awayTries || (asked is { } last && clock - last < Between)) return Next.Wait;
        asked = clock;
        Tries++;
        return Next.PutAway;
    }
}
