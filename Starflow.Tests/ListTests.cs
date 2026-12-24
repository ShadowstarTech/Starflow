using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

// One card, many values, and saving that checks itself.
public class ValueListTests
{
    private static readonly ListItem[] Zones =
    [
        new("129", "Limsa Lominsa Lower Decks", "Towns"), new("128", "Limsa Lominsa Upper Decks", "Towns"),
        new("339", "Mist", "Housing"), new("282", "Private House - Mist", "Housing"), new("341", "The Goblet", "Housing"), new("641", "Shirogane", "Housing"),
    ];

    private static readonly ListItem[] Mounts = [new("any", "Any Mount", Alone: true), new("Fenrir", "Fenrir"), new("Company Chocobo", "Company Chocobo")];

    private static Card When(string type, string value, bool all = false, bool not = false) => new() { Section = Section.When, Type = type, Value = value, All = all, Not = not };

    private static World In(uint id, string name) => new() { LoggedIn = true, TerritoryId = id, TerritoryName = name };

    [Fact]
    public void TickedZonesMatchTheWholeName()
    {
        var before = Eval.ZoneName;
        Eval.ZoneName = id => Zones.FirstOrDefault(z => z.Key == id.ToString())?.Label ?? string.Empty;
        try
        {
            var card = When(CardType.Zone, "=339|=341|=641|=129");
            Assert.True(Eval.CardMatches(card, In(339, "Mist")));
            Assert.True(Eval.CardMatches(card, In(9999, "Mist")));
            Assert.False(Eval.CardMatches(card, In(282, "Private House - Mist")));
            Assert.False(Eval.CardMatches(card, In(1, "")));
            Assert.Equal("Zone: Any of 4", card.Label);
            Assert.Equal("Zone: Mist, The Goblet, Shirogane", When(CardType.Zone, "=339|=341|=641").Label);
            Assert.Equal("Zone Mist", When(CardType.Zone, "=339").Label);
            Assert.Equal("Zone Zone 5", When(CardType.Zone, "=5").Label);
        }
        finally { Eval.ZoneName = before; }
    }

    [Theory]
    [InlineData("Mist", true)]
    [InlineData("Goblet | Mist", true)]
    [InlineData("Goblet | #282", true)]
    [InlineData("#339 | #341", false)]
    [InlineData("282", true)]
    [InlineData("=Mist", false)]
    [InlineData("=Private House - Mist", true)]
    [InlineData("/mist$/", true)]
    public void TypedZonesStillWork(string value, bool expected) =>
        Assert.Equal(expected, Eval.CardMatches(When(CardType.Zone, value), In(282, "Private House - Mist")));

    [Fact]
    public void FortyZonesFitInOneCard()
    {
        var many = Enumerable.Range(1, 40).Select(i => new ListItem((1000 + i).ToString(), $"Somewhere With a Long Name {i}")).ToArray();
        var value = ValueList.Add("", many, true, many);
        Assert.Equal(40, ValueList.Parts(value).Count);
        Assert.True(Eval.CardMatches(When(CardType.Zone, value), In(1040, "x")));
        Assert.False(Eval.CardMatches(When(CardType.Zone, value), In(1041, "x")));
        var flow = new FlowItem { Cards = [When(CardType.Zone, value)] };
        Assert.True(Share.TryRead(Share.Code([flow], out _), out var back, out _));
        Assert.Equal(value, back[0].Cards[0].Value);
    }

    [Fact]
    public void AnyIsAloneAndTicksClearIt()
    {
        var value = ValueList.Add("any", [Mounts[1]], true, Mounts);
        Assert.Equal("=Fenrir", value);
        value = ValueList.Add(value, [Mounts[2]], true, Mounts);
        Assert.Equal("=Fenrir|=Company Chocobo", value);
        Assert.Equal("any", ValueList.Add(value, [Mounts[0]], true, Mounts));
        Assert.Equal("=Company Chocobo", ValueList.Remove(value, ["=fenrir"]));
        // Ticking a row twice adds it once, and a pattern gives way to the list.
        Assert.Equal("=Fenrir", ValueList.Add("=Fenrir", [Mounts[1]], true, Mounts));
        Assert.Equal("=Fenrir", ValueList.Add("/fen.*/", [Mounts[1]], true, Mounts));
    }

    [Fact]
    public void PastedListsSayWhatTheyMissed()
    {
        var (found, missing) = ValueList.Paste("Mist, the goblet; #641\n- Limsa Lominsa Upper Decks\nNowhere | mist\nLimsa", Zones);
        Assert.Equal(["339", "341", "641", "128"], found.Select(f => f.Key));
        // Limsa fits two rows, so it isn't guessed.
        Assert.Equal(["Nowhere", "Limsa"], missing);
        Assert.Equal("641", Assert.Single(ValueList.Paste("shiro", Zones).Found).Key);
    }

    [Fact]
    public void SearchLooksAtNamesGroupsAndNumbers()
    {
        Assert.Equal(["128"], ValueList.Search(Zones, "limsa upper").Select(z => z.Key));
        Assert.Equal(4, ValueList.Search(Zones, "housing").Count);
        Assert.Equal(["129"], ValueList.Search(Zones, "#129").Select(z => z.Key));
        Assert.Equal("339", ValueList.Search(Zones, "mist")[0].Key);
    }

    [Fact]
    public void AllMeansEveryOne()
    {
        var world = new World { LoggedIn = true, States = new(StringComparer.OrdinalIgnoreCase) { "Mounted", "Flying" }, Me = new Unit { Name = "Me", Hp = 1, MaxHp = 1, Effects = ["Well Fed", "Medicated"] } };
        Assert.True(Eval.CardMatches(When(CardType.State, "Mounted|InCombat"), world));
        Assert.False(Eval.CardMatches(When(CardType.State, "Mounted|InCombat", all: true), world));
        Assert.True(Eval.CardMatches(When(CardType.State, "mounted|flying", all: true), world));
        // Not, with Any: none of these.
        Assert.True(Eval.CardMatches(When(CardType.State, "InCombat|GPose", not: true), world));
        Assert.False(Eval.CardMatches(When(CardType.State, "InCombat|Mounted", not: true), world));
        Assert.True(Eval.CardMatches(When(CardType.Effect, "Well Fed|Medicated", all: true), world));
        Assert.False(Eval.CardMatches(When(CardType.Effect, "Well Fed|Weakness", all: true), world));
    }

    [Fact]
    public void ListedStatesStillWaitForTheTitleScreenAndGpose()
    {
        Assert.True(LoggedOut.Waits(new FlowItem { Cards = [When(CardType.State, "GPose|TitleScreen")] }));
        Assert.False(LoggedOut.Waits(new FlowItem { Cards = [When(CardType.State, "GPose|InCombat")] }));
        Assert.True(LoggedOut.Waits(new FlowItem { Cards = [When(CardType.State, "LoggedIn", not: true)] }));
    }

    [Fact]
    public void NewListCardsStartWithNothingTicked()
    {
        foreach (var type in new[] { CardType.State, CardType.Place, CardType.Status, CardType.Zone, CardType.Weather, CardType.GameWindow })
        {
            var card = Catalog.Make(Section.When, type);
            Assert.Equal(string.Empty, card.Value);
            Assert.NotNull(Catalog.Missing(card));
        }
    }
}

public class SaveKeeperTests
{
    private readonly List<long> written = [];
    private string? wrong;

    private SaveKeeper Keeper() => new(written.Add, _ => wrong);

    [Fact]
    public void TypingIsOneWrite()
    {
        var saver = Keeper();
        for (var t = 0.0; t < 2; t += 0.1) { saver.Changed(t); saver.Tick(t); }
        Assert.Empty(written);
        Assert.Equal(SaveState.Waiting, saver.State);
        saver.Tick(2.5);
        Assert.Single(written);
        Assert.Equal(SaveState.Saved, saver.State);
        Assert.NotNull(saver.At);
        saver.Tick(10);
        Assert.Single(written);
    }

    [Fact]
    public void LongTypingSavesAlongTheWay()
    {
        var saver = Keeper();
        for (var t = 0.0; t < 11; t += 0.1) { saver.Changed(t); saver.Tick(t); }
        Assert.InRange(written.Count, 1, 3);
    }

    [Fact]
    public void AFailedWriteIsToldAndTriedAgain()
    {
        var saver = Keeper();
        wrong = "The disk is full.";
        saver.Changed(0);
        saver.Tick(1);
        Assert.Equal(SaveState.Failed, saver.State);
        Assert.Equal("The disk is full.", saver.Error);
        Assert.Null(saver.At);
        saver.Tick(2);
        Assert.Single(written);
        saver.Tick(4.1);
        Assert.Equal(2, written.Count);
        wrong = null;
        saver.Tick(9.2);
        Assert.Equal(SaveState.Saved, saver.State);
        Assert.Equal(string.Empty, saver.Error);
        Assert.Equal(3, written.Distinct().Count());
    }

    [Fact]
    public void AnErrorWhileWritingIsCaught()
    {
        var saver = new SaveKeeper(_ => throw new UnauthorizedAccessException("Access is denied."), _ => null);
        saver.Changed(0);
        saver.Flush(0.1);
        Assert.Equal(SaveState.Failed, saver.State);
        Assert.Equal("Access is denied.", saver.Error);
    }

    [Fact]
    public void LeavingWritesWhatIsWaiting()
    {
        var saver = Keeper();
        saver.Flush(0);
        Assert.Empty(written);
        saver.Changed(0);
        saver.Flush(0.1);
        Assert.Single(written);
        Assert.Equal(SaveState.Saved, saver.State);
    }
}
