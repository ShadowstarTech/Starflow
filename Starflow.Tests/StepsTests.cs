using System;
using System.Collections.Generic;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class StepsTests
{
    private readonly Steps steps = new();
    private TimeSpan clock;

    // Letters are states that are true. Each string is one look, a second after the one before.
    private List<bool> Run(FlowItem flow, params string[] looks)
    {
        var all = new List<bool>();
        foreach (var look in looks)
        {
            var world = new World { States = [.. look.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };
            (world.StepOf, world.Stepped) = (steps.Of, steps.Holds);
            steps.Look(flow, Section.When, world, clock);
            all.Add(Eval.SectionMatches(flow, Section.When, world));
            clock += TimeSpan.FromSeconds(1);
        }
        return all;
    }

    private static Card State(string value) => new() { Section = Section.When, Type = CardType.State, Value = value };
    private static Card Times(int count, int seconds) => new() { Section = Section.When, Type = CardType.Times, Number = count, WaitMs = seconds * 1000 };
    private static Card Then(int seconds) => new() { Section = Section.When, Type = CardType.InOrder, WaitMs = seconds * 1000 };
    private static FlowItem Flow(params Card[] cards) => new() { Cards = [.. cards] };

    [Fact]
    public void StartsOnTheThirdTimeAndCountsAgain()
    {
        var flow = Flow(State("Mounted"), Times(3, 60));
        Assert.Equal([false, false, false, false, false, false, true, true, false, false],
            Run(flow, "", "Mounted", "", "Mounted", "Mounted", "", "Mounted", "Mounted", "", "Mounted"));
        Assert.Equal("1 of 3 so far", steps.Of(flow.Cards[1])!.Value.Say);
    }

    [Fact]
    public void OldTimesDropOut()
    {
        Assert.DoesNotContain(true, Run(Flow(State("Mounted"), Times(2, 3)), "", "Mounted", "", "", "", "", "Mounted"));
        Assert.Contains(true, Run(Flow(State("Mounted"), Times(2, 5)), "", "Mounted", "", "", "Mounted"));
    }

    [Fact]
    public void WhatWasAlreadyTrueDoesNotCount() =>
        Assert.DoesNotContain(true, Run(Flow(State("Mounted"), Times(2, 60)), "Mounted", "", "Mounted"));

    [Fact]
    public void OneThenTheOther()
    {
        var flow = Flow(State("Mounted"), Then(3), State("InCombat"));
        Assert.Equal([false, false, false, true, true, false], Run(flow, "", "Mounted", "", "InCombat", "InCombat", ""));
        // The other way around.
        Assert.DoesNotContain(true, Run(flow, "", "InCombat", "", "Mounted", ""));
    }

    [Fact]
    public void TooLateDoesNotCount() =>
        Assert.DoesNotContain(true, Run(Flow(State("Mounted"), Then(3), State("InCombat")), "", "Mounted", "", "", "", "", "InCombat"));

    [Fact]
    public void ThreePartsInARow()
    {
        var flow = Flow(State("Mounted"), Then(5), State("InCombat"), Then(5), State("Swimming"));
        Assert.True(Run(flow, "", "Mounted", "InCombat", "Mounted", "Swimming")[^1]);
        steps.Clear();
        Assert.DoesNotContain(true, Run(flow, "", "Mounted", "Swimming", "InCombat", ""));
    }

    [Fact]
    public void AnOrderCanBeCountedToo()
    {
        var flow = Flow(State("Mounted"), Then(5), State("InCombat"), Times(2, 60));
        Assert.Equal([false, false, false, false, false, true], Run(flow, "", "Mounted", "InCombat", "", "Mounted", "InCombat"));
    }

    [Fact]
    public void ACardWithNothingToCountIsAGap()
    {
        Assert.Contains(Catalog.Missing(Flow(Times(3, 60))), m => m.Contains("card beside it"));
        Assert.Contains(Catalog.Missing(Flow(State("Mounted"), Then(5))), m => m.Contains("one below it"));
        Assert.Empty(Catalog.Missing(Flow(State("Mounted"), Then(5), State("InCombat"), Times(2, 60))).FindAll(m => m.Contains("beside it") || m.Contains("below it")));
    }
}
