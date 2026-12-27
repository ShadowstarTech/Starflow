using System;

namespace Starflow;

// The Wait Until card: the cards after it wait for a state, up to a limit. Value, All, and Not work as on a State card.
public static class WaitUntil
{
    public const int Usual = 120_000, Most = 3_600_000;
    public const string Stop = "stop";
    public static readonly string[] ThenKeys = [string.Empty, Stop];
    public static readonly string[] ThenNames = ["Go On Anyway", "Skip the Rest"];

    public static int Limit(Card card) => card.WaitMs > 0 ? Math.Min(card.WaitMs, Most) : Usual;
    public static bool Over(Card card, World world) => Eval.States(world, card, (card.Value ?? string.Empty).Trim()) != card.Not;
    public static string Say(Card card) => $"{card.Label}, for up to {Timing.SayMs(Limit(card))}, then {(card.Option == Stop ? "skip the rest" : "go on anyway")}";
}
