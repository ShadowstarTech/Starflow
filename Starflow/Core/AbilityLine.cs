using System;
using System.Linq;

namespace Starflow;

// One ability Starflow saw take effect. Who used it, and Target the player it was used on, if that is someone else.
public sealed record AbilityLine(string Name, string Who, string Target, bool ByMe, bool OnMe, bool Enemy, double AgeSec);

// The Ability card. Value has the names, Option whose it is, Extra the players, Number the seconds.
// No Dalamud types, so it can be tested.
public static class Abilities
{
    public const string ByMe = "by-me";
    public const string OnMe = "on-me";
    public const string Enemy = "enemy";
    public const string Near = "near";

    public static readonly string[] Keys = [ByMe, OnMe, Enemy, Near];
    public static readonly string[] Names = ["You Use It", "A Player Uses It on You", "An Enemy Uses It on You", "Any Player Nearby Uses It"];

    // The newest one that fits.
    public static AbilityLine? Find(World world, Card card, string value)
    {
        var seconds = CardTable.Seconds(card);
        var from = (card.Extra ?? string.Empty).Trim();
        return world.Abilities.Where(l => l.AgeSec <= seconds && Fits(l, card.Option)
            && (value.Length == 0 || Match.AnyOf(l.Name, value))
            && (from.Length == 0 || card.Option == Enemy || Eval.Sender(card.Option == ByMe ? l.Target : l.Who, from))).MinBy(l => l.AgeSec);
    }

    private static bool Fits(AbilityLine line, string? whose) => whose switch
    {
        OnMe => line is { OnMe: true, ByMe: false, Enemy: false },
        Enemy => line is { OnMe: true, Enemy: true },
        Near => line is { ByMe: false, Enemy: false },
        _ => line.ByMe,
    };

    // The other player in it.
    public static string? About(AbilityLine? line) => line is null || line.Enemy ? null : line.ByMe ? (line.Target.Length > 0 ? line.Target : null) : line.Who;
}
