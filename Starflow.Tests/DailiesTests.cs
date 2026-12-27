using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Dailies, items, levels, the journal, fading volumes, and the text after a bar in a token.
public class DailiesTests
{
    private static Card When(string type, string value = "", string option = "") => new() { Section = Section.When, Type = type, Value = value, Option = option };

    [Fact]
    public void AnUnknownCounterIsNoMatchWithOrWithoutNot()
    {
        var card = When(CardType.Dailies, ">=1", Dailies.Retainers);
        Assert.False(Eval.CardMatches(card, new World()));
        card.Not = true;
        Assert.False(Eval.CardMatches(card, new World()));
        var none = new World { DailySource = (key, _) => key == Dailies.Retainers ? 0 : null };
        Assert.True(Eval.CardMatches(card, none));
        card.Not = false;
        Assert.False(Eval.CardMatches(card, none));
        Assert.True(Eval.CardMatches(card, new World { DailySource = (_, _) => 2 }));
    }

    [Fact]
    public void RetainersCountOnceTheirVentureIsOver() => Assert.Equal(2, Dailies.Back([0, 100, 200, 300], 200));

    [Fact]
    public void EachCounterStartsWithARuleThatReads()
    {
        foreach (var daily in Dailies.All) Assert.False(string.IsNullOrEmpty(NumberRule.Say(daily.Usual)));
        Assert.Contains(Catalog.Missing(new FlowItem { Cards = [When(CardType.Dailies, ">=1", Dailies.Roulettes)] }), l => l.Contains("roulette"));
    }

    private static World Got(string id, string name, int count, double ago = 1) => new() { Happened = [new Moment(Moments.Item, id, name, ago, count)] };

    [Theory]
    [InlineData("", true)]
    [InlineData("=5057", true)]
    [InlineData("=505", false)]
    [InlineData("505", false)]
    [InlineData("ingot", true)]
    [InlineData("ore | ingot", true)]
    [InlineData("/^iron/", true)]
    [InlineData("tuna", false)]
    public void GotAnItemGoesByNumberOrName(string value, bool yes) =>
        Assert.Equal(yes, Eval.CardMatches(When(CardType.GotItem, value), Got("5057", "Iron Ingot", 3)));

    [Fact]
    public void WhatYouGotIsPassedOn()
    {
        var world = Got("5057", "Iron Ingot", 3);
        Assert.Equal(["Iron Ingot", "3"], Subject.Said(new FlowItem { Cards = [When(CardType.GotItem)] }, world));
        Assert.False(Eval.CardMatches(When(CardType.GotItem), Got("5057", "Iron Ingot", 3, 9)));
        var line = Assert.Single(Feed.Latest(world));
        Assert.True(Eval.CardMatches(line.Make(Section.When), world));
        var level = new World { Happened = [new Moment(Moments.Level, "WHM", "White Mage", 1, 50)] };
        Assert.True(Eval.CardMatches(When(CardType.LevelUp, ">=50"), level));
        Assert.False(Eval.CardMatches(When(CardType.LevelUp, ">=51"), level));
    }

    [Fact]
    public void GettingLotsOfItemsLeavesTheRest()
    {
        var moments = new Moments();
        var now = DateTime.UtcNow;
        moments.Add(Moments.Friend, "on", "Someone", now);
        for (var i = 0; i < 200; i++) moments.Add(Moments.Item, "1", "Shard", now);
        Assert.Contains(moments.Recent(now), m => m.Kind == Moments.Friend);
        Assert.Equal(10, moments.Recent(now).Count(m => m.Kind == Moments.Item));
    }

    [Fact]
    public void AJournalLineReadsBack()
    {
        var line = new JournalLine(new DateTime(2026, 12, 26, 21, 5, 9), "Tells", "Hello\tthere\nfriend");
        var back = JournalBook.Read(JournalBook.Write(line));
        Assert.Equal(line with { Text = "Hello there friend" }, back);
        Assert.Null(JournalBook.Read("something typed by hand"));
        Assert.Equal("Journal", JournalBook.PageOf(new Card()));
        Assert.Single(JournalBook.Find([line, line with { Page = "Duties" }], "tells", "hello"));
    }

    [Fact]
    public void AVolumeFadesAndGoesBackAsSlowly()
    {
        var fades = new Fades();
        var wrote = new List<string>();
        Assert.True(fades.Start("s", "100", "0", 2000, wrote.Add));
        Assert.Equal("0", fades.Heading("s"));
        for (var ms = 0; ms <= 2100; ms += 100) fades.Tick(TimeSpan.FromMilliseconds(ms));
        Assert.Equal("50", wrote[10]);
        Assert.Equal("0", wrote[^1]);
        Assert.Null(fades.Heading("s"));
        wrote.Clear();
        Assert.True(fades.PutBack("s", "0", "100", wrote.Add));
        fades.Finish();
        Assert.Equal(["100"], wrote);
        // Not faded, so it is written at once by whoever asked.
        Assert.False(fades.PutBack("other", "0", "100", wrote.Add));
        Assert.False(Fades.Can("IsSndMaster"));
    }

    [Fact]
    public void AFadeDoesNotHoldUpTheNextCard()
    {
        Assert.Equal(0, Timing.After(new Card { Type = CardType.Setting, Value = "SoundBgm", WaitMs = 5000 }));
        Assert.Equal(5000, Timing.After(new Card { Type = CardType.Command, WaitMs = 5000 }));
    }

    [Theory]
    [InlineData("Hi {target|nobody}", "Hi nobody")]
    [InlineData("Hi {job|nobody}", "Hi WHM")]
    [InlineData("Hi {target}", "Hi ")]
    [InlineData("{notatoken|x}", "{notatoken|x}")]
    [InlineData("{\"a|b\": \"{job}\"}", "{\"a|b\": \"WHM\"}")]
    public void ATokenCanSayWhatToUseInstead(string text, string want) => Assert.Equal(want, Tokens.Fill(text, new World { JobAbbr = "WHM" }));

    [Fact]
    public void FlowsAreFoundByTheirCardsAndClashesShow()
    {
        Card Volume() => new() { Section = Section.Do, Type = CardType.Setting, Option = "System", Value = "SoundBgm", Extra = "0" };
        var one = new FlowItem { Name = "One", Enabled = true, Cards = [Volume()] };
        var two = new FlowItem { Name = "Two", Enabled = true, Cards = [Volume()] };
        Assert.True(Catalog.Finds(one, "soundbgm"));
        Assert.True(Catalog.Finds(one, "game setting"));
        Assert.False(Catalog.Finds(one, "mogmail"));
        Assert.Equal([two], Catalog.AlsoChange(one, one.Cards[0], [one, two]));
        two.Enabled = false;
        Assert.Empty(Catalog.AlsoChange(one, one.Cards[0], [one, two]));
    }
}
