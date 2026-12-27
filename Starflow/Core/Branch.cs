using System.Collections.Generic;

namespace Starflow;

// Only If, Otherwise, and Either Way: which part of a Do or After list runs. No Dalamud types, so it can be tested.
// Only If looks at states (Value), or with Option "text" at a value: Extra is the text, and Value is what it has to be.
public static class Branch
{
    public const string Text = "text";

    public static bool IsMark(string type) => type is CardType.OnlyIf or CardType.Otherwise or CardType.EitherWay;

    public static bool Holds(Card card, World world) => (card.Option == Text
        ? PluginValue.Matches(Tokens.Fill(card.Extra ?? string.Empty, world), Tokens.Fill(card.Value ?? string.Empty, world))
        : Eval.States(world, card, (card.Value ?? string.Empty).Trim())) != card.Not;

    // Which mark to skip to from this one, the end of the list, or null to go on with the next card.
    public static int? Jump(IReadOnlyList<Card> cards, int at, bool holds)
    {
        var from = cards[at].Type;
        if (from == CardType.EitherWay || (from == CardType.OnlyIf && holds)) return null;
        for (var i = at + 1; i < cards.Count; i++)
            if (cards[i].Type is CardType.EitherWay or CardType.OnlyIf || (cards[i].Type == CardType.Otherwise && from == CardType.OnlyIf)) return i;
        return cards.Count;
    }
}

// The Do Again card: Do starts over from the top. Number is how many more times, and 0 goes on until the flow stops.
public static class DoAgain
{
    public const int Usual = 60_000, Least = 5_000, TimesMax = 100;

    public static int Gap(Card card) => card.WaitMs > 0 ? System.Math.Max(Least, card.WaitMs) : Usual;

    // Run by hand, nothing would stop it, so it needs a number.
    public static bool More(Card card, int round, bool byHand) => card.Number > 0 ? round < System.Math.Min(card.Number, TimesMax) : !byHand;
}

// The Ask a Question card. Value is the question, Extra the answers, and Flag lets only the first answer go on.
public sealed record Question(string FlowId, string FlowName, Card Card, string Text, IReadOnlyList<string> Answers, double LeftSec)
{
    public const int Usual = 60_000, Most = 600_000, AnswersMax = 4;
    private static readonly string[] YesNo = ["Yes", "No"];

    public static int Limit(Card card) => card.WaitMs > 0 ? System.Math.Min(card.WaitMs, Most) : Usual;

    public static IReadOnlyList<string> Choices(Card card)
    {
        var list = new List<string>();
        foreach (var part in (card.Extra ?? string.Empty).Split('|', System.StringSplitOptions.TrimEntries | System.StringSplitOptions.RemoveEmptyEntries))
            if (list.Count < AnswersMax && !list.Contains(part)) list.Add(part);
        return list.Count == 0 ? YesNo : list;
    }
}
