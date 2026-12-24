using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;

namespace Starflow.Tests;

public sealed class ModeTests
{
    private static readonly DateTime Start = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EveryStateIsListedOnceAndExplained()
    {
        Assert.Equal(StateTable.All.Count, StateTable.All.Select(s => s.Key.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(StateTable.All.Count, StateTable.All.Select(s => s.Label.ToLowerInvariant()).Distinct().Count());
        Assert.All(StateTable.All, s =>
        {
            Assert.Contains(s.Group, StateTable.Groups);
            Assert.EndsWith(".", s.Hint);
        });
        Assert.Equal(StateTable.All.Count, StateTable.Search("").Count);
    }

    [Theory]
    [InlineData("gpose", "GPose")]
    [InlineData("photo", "GPose")]
    [InlineData("furnish", "BuildMode")]
    [InlineData("bard", "Performing")]
    [InlineData("instrument", "Performing")]
    [InlineData("retainer", "SummoningBell")]
    [InlineData("alt tab", "Background")]
    public void StatesAreFoundByOtherWords(string text, string key) => Assert.Contains(StateTable.Search(text), s => s.Key == key);

    [Fact]
    public void ChipsUseTheListedName()
    {
        Assert.Equal("Playing Bard Music", new Card { Type = CardType.State, Value = "Performing" }.Label);
        Assert.Equal("In Combat", new Card { Type = CardType.State, Value = "incombat" }.Label);
        Assert.Equal("Dungeon", StateTable.Label("Dungeon"));
    }

    private static World Seen(HealthWatch watch, double at) => new() { LoggedIn = true, Health = watch.Recent(Start.AddSeconds(at)) };

    private static Card Change(string option, string value = "", string names = "") =>
        new() { Section = Section.When, Type = CardType.HealthChange, Option = option, Value = value, Extra = names, Number = 5 };

    [Fact]
    public void HealthNoticesDownRaisedAndHits()
    {
        var watch = new HealthWatch();
        void At(double sec, int hp) => watch.See([new Pulse("Ann Ash", "party", hp, 1000), new Pulse("Me Myself", "me", 900, 1000)], Start.AddSeconds(sec));
        At(0, 1000);
        At(1, 950);
        Assert.Empty(watch.Recent(Start.AddSeconds(1)));
        At(2, 500);
        At(3, 0);
        Assert.True(Eval.CardMatches(Change("down|party-others"), Seen(watch, 3)));
        Assert.True(Eval.CardMatches(Change("down|party"), Seen(watch, 3)));
        Assert.False(Eval.CardMatches(Change("down|me"), Seen(watch, 3)));
        Assert.False(Eval.CardMatches(Change("down|near"), Seen(watch, 3)));
        Assert.False(Eval.CardMatches(Change("down|party-others", names: "Bob Birch"), Seen(watch, 3)));
        Assert.True(Eval.CardMatches(Change("hit|party-others", "45%"), Seen(watch, 3)));
        Assert.False(Eval.CardMatches(Change("hit|party-others", "46%"), Seen(watch, 3)));
        Assert.False(Eval.CardMatches(Change("raised|party-others"), Seen(watch, 3)));
        At(4, 0);
        Assert.Single(Seen(watch, 4).Health, l => l.What == "down");
        At(5, 200);
        Assert.True(Eval.CardMatches(Change("raised|anyone"), Seen(watch, 5)));
        Assert.False(Eval.CardMatches(Change("down|party-others"), Seen(watch, 9)));
    }

    [Fact]
    public void ComingIntoViewOrSyncingIsNotAnEvent()
    {
        var watch = new HealthWatch();
        watch.See([new Pulse("Ann Ash", "near", 1000, 1000)], Start);
        // Ten seconds out of sight, then found on the floor.
        watch.See([new Pulse("Ann Ash", "near", 0, 1000)], Start.AddSeconds(10));
        watch.See([new Pulse("Bob Birch", "near", 0, 1000)], Start.AddSeconds(10));
        watch.See([new Pulse("Cat Cedar", "me", 90000, 90000)], Start.AddSeconds(10));
        watch.See([new Pulse("Cat Cedar", "me", 3000, 3000)], Start.AddSeconds(11));
        Assert.Empty(watch.Recent(Start.AddSeconds(11)));
    }

    [Theory]
    [InlineData("down|party-others", "", "Another Party Member Goes Down")]
    [InlineData("down|me", "", "You Go Down")]
    [InlineData("raised|near", "Ann Ash", "Ann Ash Gets Back Up")]
    [InlineData("hit|me", "", "You Take a Big Hit 30%+")]
    public void HealthChipsReadPlainly(string option, string names, string label) => Assert.Equal(label, Change(option, names: names).Label);

    [Fact]
    public void TheFeedIsNewestFirstAndEachLineMakesACardThatFits()
    {
        var world = new World
        {
            LoggedIn = true,
            Chat = [new ChatLine("tell", "Fay Fir@Gilgamesh", "a secret", 2, false), new ChatLine("tell", "Fay Fir", "mine", 1, true), new ChatLine("say", "Gus Gum", "hi", 1, false)],
            Emotes = [new EmoteLine("Blow Kiss", "/blowkiss", "Ann Ash@Gilgamesh", true, false, 1), new EmoteLine("Wave", "/wave", "Me Myself", false, true, 4), new EmoteLine("Bow", "/bow", "Bob Birch", false, false, 0)],
            Health = [new HealthLine("down", "party", "Eve Elm@Gilgamesh", 100, 3), new HealthLine("hit", "me", "Me Myself", 35, 0.5), new HealthLine("hit", "me", "Me Myself", 12, 0), new HealthLine("hit", "near", "Gus Gum", 90, 0)],
            Happened =
            [
                new Moment(Moments.Invited, "party", "Ann Ash@Gilgamesh", 0.8), new Moment(Moments.Friend, "off", "Bob Birch", 4.1),
                new Moment(Moments.Party, "leader", "", 4.2), new Moment(Moments.Arrived, "zone", "Limsa Lominsa", 4.3),
                new Moment(Moments.Commended, "", "", 4.4, 3), new Moment(Moments.Duty, "pop", "The Vault", 4.5), new Moment(Moments.Arrived, "login", "Me Myself", 400),
            ],
        };
        var feed = Feed.Latest(world);
        Assert.Equal(["You lost 35% of your HP", "Party invite from Ann Ash", "Ann Ash used Blow Kiss on you", "Tell from Fay Fir", "Eve Elm went down", "You used Wave",
            "Bob Birch logged out", "You Became the Leader", "Arrived in Limsa Lominsa", "3 commendations"], feed.Select(l => l.Text));
        Assert.Equal(12, Feed.Latest(world, 50).Count);
        Assert.Equal("6 min ago", Feed.Latest(world, 50)[^1].Ago);
        Assert.All(Feed.Latest(world, 11), l =>
        {
            var card = l.Make(Section.When);
            Assert.Null(Catalog.Missing(card));
            Assert.True(Eval.CardMatches(card, world), $"{l.Text} -> {card.Label}");
        });
    }

    private static Person P(string name, float far, bool target = false, int hp = 100) => new(name, "Gilgamesh", 1, Vector3.Zero, far) { IsTarget = target, Hp = hp, MaxHp = 100 };

    [Fact]
    public void AFlowIsAboutThePlayerItsWhenFound()
    {
        var world = new World
        {
            LoggedIn = true,
            Target = "player",
            People = [P("Ann Ash", 12), P("Bob Birch", 4, target: true), P("Cat Cedar", 6, hp: 0)],
            Party = [new Unit { Name = "Dee Dogwood", Hp = 90, MaxHp = 100 }, new Unit { Name = "Eve Elm", Hp = 20, MaxHp = 100 }],
            Chat = [new ChatLine("tell", "Fay Fir@Gilgamesh", "hi", 20, false), new ChatLine("tell", "Gus Gum@Gilgamesh", "hello", 2, false)],
        };
        string About(string type, string option = "", string value = "", string extra = "", int number = 0, bool not = false)
        {
            var flow = new FlowItem();
            flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Zone, Value = "nowhere at all" });
            flow.Cards.Add(new Card { Section = Section.When, Type = type, Option = option, Value = value, Extra = extra, Number = number, Not = not });
            return Subject.Of(flow, world);
        }

        Assert.Equal("Bob Birch@Gilgamesh", About(CardType.Target, value: "player"));
        Assert.Equal("Cat Cedar@Gilgamesh", About(CardType.NearPlayer, "down|anyone", ">=1", number: 30));
        Assert.Equal("Eve Elm", About(CardType.Vitals, "hp", "<50%", "party-any"));
        Assert.Equal("Gus Gum@Gilgamesh", About(CardType.Tell, number: 30));
        Assert.Equal(string.Empty, About(CardType.Tell, number: 1));
        Assert.Equal(string.Empty, About(CardType.Target, value: "npc", not: true));
        Assert.Equal(string.Empty, About(CardType.PartyDown, value: ">=1"));

        world.About = "Eve Elm@Gilgamesh";
        Assert.Equal("Eve Elm fell", Tokens.Fill("{who} fell", world));
        Assert.Equal("Eve Elm", PlayerActs.Find(new Card { Option = "target", Extra = "who" }, world, out _)?.Name);
        world.About = string.Empty;
        Assert.Null(PlayerActs.Find(new Card { Option = "target", Extra = "who" }, world, out var why));
        Assert.Contains("set off", why);
    }
}
