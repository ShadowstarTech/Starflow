using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Which waiting pair requests a card answers. Pairing loads that person's mods on your PC and shows them yours, so a card
// starts with friends, and a name only counts when the world fits too. No Dalamud types, so it can be tested.
public static class SyncAsks
{
    public const string Accept = "accept", Dismiss = "dismiss";
    public const string Friends = "friends", Names = "names", Anyone = "anyone";
    // In one go. The rest wait for the next time.
    public const int Max = 5;

    public static readonly string[] Keys = [Accept, Dismiss];
    public static readonly string[] KeyNames = ["Accept", "Dismiss"];
    public static readonly string[] WhoKeys = [Friends, Names, Anyone];
    public static readonly string[] WhoNames = ["Friends", "People I Pick", "Anyone"];
    public static readonly string[] PluginKeys = ["any", "lightless", "playersync"];
    public static readonly string[] PluginNames = ["Any of These", "Lightless Sync", "PlayerSync"];

    // The ones this card answers, or none and why.
    public static List<SyncAsk> Pick(Card card, IReadOnlyList<SyncAsk> waiting, IReadOnlyCollection<string> friends, out string why)
    {
        why = string.Empty;
        var here = waiting.Where(a => CardTable.Or(card.Value, "any") is var from && (from == "any" || a.Plugin == from)).ToList();
        if (here.Count == 0) { why = "No pair request is waiting."; return []; }
        var who = CardTable.Or(card.Detail, Friends);
        if (who == Friends && friends.Count == 0) { why = "Your friend list isn't loaded yet. Open it once."; return []; }
        if (who == Names && CardTable.Blank(card.Extra)) { why = "Nobody is picked on the card."; return []; }
        var fits = here.Where(a => who == Anyone || (who == Friends ? friends.Any(f => Same(a.Name, f)) : Eval.Words(card.Extra).Any(n => Same(a.Name, n)))).Take(Max).ToList();
        if (fits.Count > 0) return fits;
        var first = here[0].Name;
        why = first.Length == 0 ? "The request came without a name, so it wasn't answered."
            : !first.Contains('@') ? $"Starflow can't tell which world {first} is from, so it wasn't answered."
            : $"{first} isn't {(who == Friends ? "on your friend list" : "one of the people picked")}.";
        return [];
    }

    // A name with a world only fits that world. One you typed without a world fits any.
    public static bool Same(string asked, string wanted)
    {
        var (name, world) = Split(asked);
        var (want, home) = Split(wanted.TrimStart('='));
        return name.Length > 0 && name.Equals(want, StringComparison.OrdinalIgnoreCase) && (home.Length == 0 || home.Equals(world, StringComparison.OrdinalIgnoreCase));
    }

    private static (string Name, string World) Split(string text)
    {
        var parts = text.Split('@', 2, StringSplitOptions.TrimEntries);
        return (parts[0], parts.Length > 1 ? parts[1] : string.Empty);
    }
}
