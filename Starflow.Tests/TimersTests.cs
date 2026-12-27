using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Timers, macros, the checkup, a flow in words, and what counts as reacting.
public class TimersTests
{
    private static readonly DateTime Now = new(2026, 12, 26, 20, 0, 0, DateTimeKind.Utc);
    private static Card Of(Section section, string type, string value = "") => new() { Section = section, Type = type, Value = value };

    [Fact]
    public void ATimerCountsDownAndIsForgottenLater()
    {
        var all = new List<RunningTimer>();
        Assert.True(Timers.Start(all, "Tea", 60_000, Now, true));
        Assert.Equal(60, Timers.Left(all, " tea ", Now));
        Assert.Null(Timers.Left(all, "Food", Now));
        Assert.Single(Timers.OnScreen(all, Now.AddSeconds(63)));
        Assert.Empty(Timers.OnScreen(all, Now.AddSeconds(70)));
        // Starting it again takes the place of the old one.
        Timers.Start(all, "TEA", 5000, Now, false);
        Assert.Single(all);
        Timers.Start(all, "Food", 5000, Now.AddMinutes(20), false);
        Assert.Equal(["Food"], all.Select(t => t.Name));
        Assert.True(Timers.End(all, "food"));
    }

    [Fact]
    public void TheTimerCardKnowsRunningFromDone()
    {
        World At(double? left) => new() { TimerSource = name => name == "Tea" ? left : null };
        var done = Of(Section.When, CardType.Timer, "Tea");
        done.Number = 5;
        Assert.False(Eval.CardMatches(done, At(3)));
        Assert.True(Eval.CardMatches(done, At(-2)));
        Assert.False(Eval.CardMatches(done, At(-6)));
        Assert.False(Eval.CardMatches(done, At(null)));
        done.Option = Timers.Running;
        Assert.True(Eval.CardMatches(done, At(3)));
        Assert.Equal("1:05 left", Tokens.Fill("{t:Tea|no} left", new World { TimerSource = _ => 64.2 }));
        Assert.Equal("no timer", Tokens.Fill("{t:Tea|no timer}", At(-1)));
    }

    [Theory]
    [InlineData("10 Tea", 600_000, "Tea")]
    [InlineData("90s", 90_000, "Timer")]
    [InlineData("1.5h Long Nap", 5_400_000, "Long Nap")]
    [InlineData("tea", 0, null)]
    [InlineData("0", 0, null)]
    [InlineData("", 0, null)]
    public void ATimerIsReadFromACommand(string text, int length, string? name)
    {
        Assert.Equal(name is not null, Timers.TryRead(text, out var milliseconds, out var called));
        if (name is null) return;
        Assert.Equal((length, name), (milliseconds, called));
    }

    [Fact]
    public void AMacroBecomesCards()
    {
        var cards = MacroText.Read("/micon \"Dance\" emote\n/dance <wait.3>\nHello all\r\n/wait 2\n/bow motion\n/wait\n", Section.Do, out var left);
        Assert.Equal(["/dance", "", "/bow motion"], cards.Select(c => c.Value));
        Assert.Equal(5000, cards[1].WaitMs);
        Assert.Equal(2, left);
        Assert.Empty(MacroText.Read("just words", Section.Do, out _));
    }

    [Fact]
    public void ListsThatGoOnByThemselvesHoldOffOnActions()
    {
        foreach (var type in new[] { CardType.Again, CardType.WaitUntil, CardType.OnlyIf })
            Assert.True(Catalog.IsReactive(new FlowItem { Cards = [Of(Section.Do, type, "InCombat")] }), type);
        foreach (var type in new[] { CardType.Every, CardType.Timer })
            Assert.True(Catalog.IsReactive(new FlowItem { Cards = [Of(Section.When, type)] }), type);
        Assert.False(Catalog.IsReactive(new FlowItem { Cards = [Of(Section.When, CardType.State, "Mounted"), Of(Section.Do, CardType.Ask, "Sure?")] }));
    }

    [Fact]
    public void AnOtherwiseNeedsAnOnlyIf()
    {
        FlowItem Flow(params string[] types) => new() { Cards = [Of(Section.When, CardType.State, "Mounted"), .. types.Select(t => Of(Section.Do, t, t == CardType.OnlyIf ? "Mounted" : "x"))] };
        Assert.Empty(Catalog.Missing(Flow(CardType.OnlyIf, CardType.Notice, CardType.Otherwise, CardType.Notice)));
        Assert.Single(Catalog.Missing(Flow(CardType.Otherwise, CardType.Notice)));
        Assert.Single(Catalog.Missing(Flow(CardType.OnlyIf, CardType.Notice, CardType.EitherWay, CardType.Otherwise, CardType.Notice)));
        Assert.Single(Catalog.Missing(Flow(CardType.Notice, CardType.OnlyIf)));
    }

    [Fact]
    public void TheCheckupFindsWhatIsWrong()
    {
        Card Volume() => new() { Section = Section.Do, Type = CardType.Setting, Option = "System", Value = "SoundBgm", Extra = "0" };
        var one = new FlowItem { Name = "One", Enabled = true, Cards = [Of(Section.When, CardType.State, "Mounted"), Volume(), Of(Section.Do, CardType.Again), Of(Section.Do, CardType.Notice, "late")] };
        var two = new FlowItem { Name = "Two", Enabled = true, Cards = [Of(Section.When, CardType.State, "Flying"), Volume(), Of(Section.Do, CardType.Lifestream, "home")] };
        var found = Checkup.Look([one, two], _ => null, _ => null);
        Assert.Contains(found, t => t.Flow == one && t.Say.Contains("Do Again"));
        Assert.Contains(found, t => t.Flow == two && t.Say.Contains("Lifestream") && t.Bad);
        Assert.Single(found, t => t.Say.Contains("same priority"));
        (one.Enabled, two.Enabled) = (false, false);
        Assert.Empty(Checkup.Look([one, two], _ => null, _ => null));
    }

    [Fact]
    public void AFlowReadsAsText()
    {
        var flow = new FlowItem { Name = "Calm", Cards = [Of(Section.When, CardType.State, "Mounted"), Of(Section.When, CardType.Or), Of(Section.When, CardType.State, "Flying"), Of(Section.Do, CardType.Notice, "hi")] };
        var text = Starflow.Words.Say(flow);
        Assert.StartsWith("Calm\nWhen: ", text);
        Assert.Contains(", or else ", text);
        Assert.Contains("Do: Notice hi", text);
    }
}
