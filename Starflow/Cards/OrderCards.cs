using System;
using static Starflow.CardTable;

namespace Starflow;

// When cards about the other cards beside them: how often, and in which order. Core/Steps.cs keeps the count.
internal static class OrderCards
{
    private const string Group = "Time";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Times, "How Many Times", "The other cards came true, say, 3 times", Group) with
        {
            Find = "count often repeat again within minutes",
            BlankOk = true,
            Start = c => { c.Number = Steps.UsualTimes; c.WaitMs = Steps.UsualWindow; },
            Match = (w, c, _) => w.StepOf?.Invoke(c)?.On == true,
            Chip = c => $"{Steps.Need(c)} Times in {Timing.Say(Steps.Window(c).TotalSeconds)}",
            Now = (w, c) => w.StepOf?.Invoke(c)?.Say ?? "counts while the flow is on",
        },
        CardInfo.When(CardType.InOrder, "In Order", "Cards above first, then the ones below", Group) with
        {
            Find = "then after next sequence followed by",
            BlankOk = true,
            Start = c => c.WaitMs = Steps.UsualWithin,
            Match = (w, c, _) => w.StepOf?.Invoke(c)?.On == true,
            Chip = c => $"Then, in {Timing.Say(Steps.Window(c).TotalSeconds)}",
            Now = (w, c) => w.StepOf?.Invoke(c)?.Say ?? "watches while the flow is on",
        },
    ];
}
