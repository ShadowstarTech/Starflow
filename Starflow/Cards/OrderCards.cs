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
        // Core/Eval.cs splits the section at each one.
        CardInfo.When(CardType.Or, "Or", "Cards above it, or the ones below", Group) with
        {
            Find = "either any group alternative else",
            BlankOk = true,
            Match = (_, _, _) => false,
            Chip = _ => "Or",
            Now = (_, _) => "either side is enough",
        },
        CardInfo.When(CardType.Timer, "Timer", "One you started ran out, or still runs", Group) with
        {
            Find = "countdown alarm done stopwatch minutes",
            BlankOk = true,
            Reactive = true,
            Start = c => c.Number = 5,
            Match = (w, c, v) => w.TimerLeft(v) is { } left && (c.Option == Timers.Running ? left > 0 : left <= 0 && -left <= (c.Number <= 0 ? 5 : c.Number)),
            Chip = c => $"{Timers.Name(c.Value)} {(c.Option == Timers.Running ? "Running" : "Ran Out")}",
            Now = (w, c) => w.TimerLeft(c.Value) switch { null => "not started", <= 0 => "ran out", var left => $"{Timers.Say(left.Value)} left" },
            Typed = TypedText.Value,
        },
        // Core/Repeats.cs keeps the time.
        CardInfo.When(CardType.Every, "Every So Often", "For a moment, every 30 minutes or so", Group) with
        {
            Find = "timer interval repeat reminder minutes hourly loop",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.WaitMs = Repeats.Usual; c.Number = 5; },
            Match = (w, c, _) => w.StepOf?.Invoke(c)?.On == true,
            Chip = c => $"Every {Timing.Say(Repeats.Length(c).TotalSeconds)}",
            Now = (w, c) => w.StepOf?.Invoke(c)?.Say ?? "the time runs while the flow is on",
        },
    ];
}
