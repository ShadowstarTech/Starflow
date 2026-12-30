using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// What the Venue window keeps: opening hours, a set list, and your regulars. In your settings only, so sharing a flow leaves it out.
[Serializable]
public sealed class VenueBook
{
    public List<OpenTime> Hours { get; set; } = [];
    public SetList Songs { get; set; } = new();
    public List<Regular> Regulars { get; set; } = [];

    // Tonight's count and who was greeted. In memory only, and gone when the game closes.
    public static DoorCount Door { get; } = new();
    public static Greets Greeted { get; } = new();
}

public sealed partial class World
{
    public VenueBook Venue { get; init; } = new();
}

// Someone you know, as First Last@World or the name alone, and what you noted.
[Serializable]
public sealed class Regular
{
    public string Name { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

public static class Regulars
{
    public const int NameMax = 50, NoteMax = 60;

    // A name without a world fits that name on any world.
    public static Regular? Find(IReadOnlyList<Regular> all, string? who)
    {
        if (all.Count == 0 || string.IsNullOrWhiteSpace(who)) return null;
        var name = who.Split('@')[0];
        return all.FirstOrDefault(r => r.Name.Equals(who, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(r => (!r.Name.Contains('@') || !who.Contains('@')) && r.Name.Split('@')[0].Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public static bool Add(List<Regular> all, string? who)
    {
        var name = (who ?? string.Empty).Replace("|", string.Empty).Trim();
        if (name.Length is 0 or > NameMax || all.Exists(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return false;
        all.Add(new Regular { Name = name });
        return true;
    }

    // As a card's list of names, each one exact.
    public static string Names(IEnumerable<Regular> all) => string.Join('|', all.Where(r => r.Name.Length > 0).Select(r => "=" + r.Name.Split('@')[0]).Distinct(StringComparer.OrdinalIgnoreCase));

    // The note on whoever set off the flow, or else on the closest regular.
    public static string Note(World w) => (w.About.Length > 0 ? Find(w.Venue.Regulars, w.About) : Near(w) is { } near ? Find(w.Venue.Regulars, near.Key) : null)?.Note ?? string.Empty;

    public static Person? Near(World w) => w.Venue.Regulars.Count == 0 ? null : w.People.Where(p => p.Regular).MinBy(p => p.Far);
}
