using System;
using System.Collections.Generic;

namespace Starflow;

// Works out whose note it is from where it sounds. No Dalamud types, so it can be tested.
public static class BardSpots
{
    // What the engine keeps a muted bard under, with the card's id after it.
    public const string Slot = "bard:";
    // A note sounds at its player, give or take a step.
    public const float Reach = 1.5f;

    public readonly record struct Bard(float X, float Y, float Z, bool Muted);

    // The closest bard to the note, when that one is muted. With two bards on one spot, there is no telling.
    public static bool Mutes(float x, float y, float z, IReadOnlyList<Bard> bards)
    {
        var (best, muted) = (Reach * Reach, false);
        foreach (var b in bards)
        {
            var (dx, dy, dz) = (b.X - x, b.Y - y, b.Z - z);
            // The sound can sit at the hands or the head, so height counts for less.
            var far = dx * dx + dz * dz + dy * dy / 9;
            if (far < best) (best, muted) = (far, b.Muted);
        }
        return muted;
    }
}
