using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Or and Every So Often.
public class JointTests
{
    private static Card State(string value) => new() { Section = Section.When, Type = CardType.State, Value = value };
    private static Card Or() => new() { Section = Section.When, Type = CardType.Or };
    private static Card Every(int seconds, int stays = 1) => new() { Section = Section.When, Type = CardType.Every, WaitMs = seconds * 1000, Number = stays };
    private static FlowItem Flow(params Card[] cards) => new() { Cards = [.. cards] };
    private static bool Holds(FlowItem flow, params string[] states) => Eval.SectionMatches(flow, Section.When, new World { States = [.. states] });

    [Fact]
    public void EitherSideOfAnOrIsEnough()
    {
        var flow = Flow(State("Mounted"), State("Flying"), Or(), State("Swimming"));
        Assert.True(Holds(flow, "Swimming"));
        Assert.True(Holds(flow, "Mounted", "Flying"));
        Assert.False(Holds(flow, "Mounted"));
        Assert.False(Holds(flow));
    }

    [Fact]
    public void AnOrWithNothingBesideItIsNotReady()
    {
        Assert.Contains(Catalog.Missing(Flow(State("Mounted"), Or())), l => l.Contains("above it and one below it"));
        Assert.DoesNotContain(Catalog.Missing(Flow(State("Mounted"), Or(), State("Flying"))), l => l.Contains("above it and one below it"));
        // It still works by the side that has cards.
        Assert.True(Holds(Flow(Or(), State("Mounted"), Or()), "Mounted"));
        Assert.False(Holds(Flow(Or())));
    }

    [Fact]
    public void EveryRunsWhileTheOthersAreTrueAndStartsOver()
    {
        var steps = new Steps();
        var flow = Flow(State("Mounted"), Every(10));
        var hits = new List<int>();
        for (var i = 0; i < 60; i++)
        {
            var on = i is < 25 or >= 30;
            var world = new World { States = on ? ["Mounted"] : [], StepOf = steps.Of, Stepped = steps.Holds };
            steps.Look(flow, Section.When, world, TimeSpan.FromSeconds(i));
            if (Eval.SectionMatches(flow, Section.When, world)) hits.Add(i);
        }
        Assert.Equal([10, 20, 40, 50], hits);
        steps.Forget(flow);
        Assert.Null(steps.Of(flow.Cards[1]));
    }

    [Fact]
    public void EveryCanBeCountedAndSitsOnItsOwnSideOfAnOr()
    {
        var steps = new Steps();
        var flow = Flow(State("Mounted"), Every(10), Or(), State("Swimming"));
        var hits = 0;
        for (var i = 0; i < 40; i++)
        {
            // Swimming is the other side, so it does not stop the time.
            var world = new World { States = ["Mounted"], StepOf = steps.Of, Stepped = steps.Holds };
            steps.Look(flow, Section.When, world, TimeSpan.FromSeconds(i));
            if (Eval.SectionMatches(flow, Section.When, world)) hits++;
        }
        Assert.Equal(3, hits);
    }
}
