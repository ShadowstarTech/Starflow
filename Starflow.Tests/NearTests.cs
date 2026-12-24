using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;

namespace Starflow.Tests;

// Random picks, the people and places around you, minions, and player actions.
public class NearTests
{
    private static Person P(string name, float far, uint id = 0) => new(name, "Siren", id == 0 ? (uint)name.GetHashCode() : id, new Vector3(far, 0, 0), far);

    private static World Of(params Person[] people) => new()
    {
        LoggedIn = true, TerritoryId = 129, CharacterName = "Wind-up Me", HomeWorldName = "Siren", People = [.. people], Nearby = people.Count(p => p.Far <= 30),
        Targeters = people.Where(p => p.OnMe).Select(p => p.Name).ToList(),
    };

    private static Card When(string type, string value = "", string option = "", string extra = "", int number = 0) =>
        new() { Section = Section.When, Type = type, Value = value, Option = option, Extra = extra, Number = number };

    private static Card Do(string pick, int weight = 1) => new() { Section = Section.Do, Type = CardType.Notice, Value = "x", Pick = pick, Weight = weight };

    // ---------- random picks ----------

    [Fact]
    public void OneOfAGroupRunsAndTheRestAlwaysDo()
    {
        List<Card> cards = [Do(""), Do("A"), Do("a"), Do("B"), Do("")];
        var last = new Dictionary<string, string>();
        for (var i = 0; i < 50; i++)
        {
            var ran = Picks.Choose(cards, last, "f", Random.Shared.Next);
            Assert.Equal(4, ran.Count);
            Assert.Contains(cards[0], ran);
            Assert.Contains(cards[4], ran);
            Assert.Contains(cards[3], ran);
            Assert.Single(ran, c => Picks.Group(c) == "A");
        }
        Assert.Equal("Some at Random", Picks.Mode(cards));
        Assert.Equal("1 in 2", Picks.Odds(cards, cards[1]));
    }

    [Fact]
    public void ThreeOrMoreDoNotRepeatAndWeightsCount()
    {
        List<Card> cards = [Do("A"), Do("A"), Do("A", 2)];
        var last = new Dictionary<string, string>();
        var before = string.Empty;
        for (var i = 0; i < 50; i++)
        {
            var pick = Assert.Single(Picks.Choose(cards, last, "f", Random.Shared.Next));
            Assert.NotEqual(before, pick.Id);
            before = pick.Id;
        }
        Assert.Same(cards[2], Picks.Choose(cards, new Dictionary<string, string>(), "f", n => n - 1).Single());
        Assert.Same(cards[1], Picks.Choose(cards, new Dictionary<string, string>(), "f", _ => 1).Single());
        Assert.Equal("50%", Picks.Odds(cards, cards[2]));
        Assert.Equal("One at Random", Picks.Mode(cards));
        Assert.Equal("All of These", Picks.Mode([Do(""), Do("")]));
    }

    [Fact]
    public void ACardWithoutAPickKeepsWorkingFromAnOlderCode()
    {
        Assert.True(Share.TryRead("""{"Name":"Old","Cards":[{"Section":"Do","Type":"notice","Value":"hi"}]}""", out var flows, out _));
        Assert.Equal(string.Empty, Picks.Group(flows[0].Cards[0]));
        Assert.Equal(1, Picks.Weight(flows[0].Cards[0]));
    }

    // ---------- people ----------

    [Fact]
    public void ABardUpCloseIsNotABardFarAway()
    {
        var world = Of(P("Far Bard", 40) with { Music = true }, P("Close Friend", 5) with { Friend = true });
        bool Is(int range, string option, string extra = "") => Eval.CardMatches(When(CardType.NearPlayer, ">=1", option, extra, range), world);
        Assert.False(Is(15, "music|anyone"));
        Assert.True(Is(45, "music|anyone"));
        Assert.True(Is(45, "music", "far bard"));
        Assert.False(Is(45, "music", "Someone Else"));
        Assert.True(Is(15, "any|friends"));
        Assert.False(Is(50, "music|friends"));
        Assert.Equal("Far Bard", Tokens.Fill("{performer}", world));
        Assert.Equal("Close Friend is 5 away", Tokens.Fill("{near} is {neardistance} away", world));
    }

    private static Card Doing(string option, string detail, string count = ">=1")
    {
        var card = When(CardType.NearPlayer, count, option, "", 20);
        card.Detail = detail;
        return card;
    }

    [Fact]
    public void SomeoneWithOrWithoutAnEffect()
    {
        var world = Of(P("Fed One", 5) with { Effects = ["Well Fed", "Sprint"] }, P("Hungry One", 6) with { Effects = [] }, P("Unknown One", 7));
        Assert.True(Eval.CardMatches(Doing("effect", "well fed", "=1"), world));
        Assert.True(Eval.CardMatches(Doing("effect", "Medicated | Sprint", "=1"), world));
        Assert.False(Eval.CardMatches(Doing("effect", "Medicated"), world));
        // Someone whose effects are not known counts for neither.
        Assert.True(Eval.CardMatches(Doing("no-effect", "Well Fed", "=1"), world));
        Assert.False(Eval.CardMatches(Doing("no-effect", ""), world));
        Assert.Equal("Player without Well Fed within 20 yalms", Doing("no-effect", "Well Fed").Label);
        Assert.Equal("effect name", Catalog.Missing(Doing("effect", " ")));
    }

    [Fact]
    public void SomeoneTargetingAPlayerYouName()
    {
        var world = Of(P("Looks Away", 5) with { Targets = "Rhea Sun@Siren" }, P("Looks Nowhere", 6));
        Assert.True(Eval.CardMatches(Doing("at-name", "Rhea Sun", "=1"), world));
        Assert.True(Eval.CardMatches(Doing("at-name", "Someone Else | rhea sun@siren"), world));
        Assert.False(Eval.CardMatches(Doing("at-name", "Someone Else"), world));
        Assert.Contains("targeting", Catalog.Missing(Doing("at-name", "")));

        var flow = new FlowItem { Cards = [Doing("at-name", "Rhea Sun")] };
        Assert.True(People.AnyAsks([flow]));
        Assert.False(People.AnyAsks([new FlowItem { Cards = [Doing("music", "")] }]));
        foreach (var tick in new[] { false, true })
        {
            var draft = PublishForm.Make(flow, "Looks", "about", [], tick ? [flow.Cards[0].Id] : [])!;
            Assert.DoesNotContain("Rhea", Share.One(draft.Flow));
            Assert.True(draft.Flow.Cards[0].Off);
        }
        Assert.Equal("Well Fed", PublishForm.Make(new FlowItem { Cards = [Doing("effect", "Well Fed")] }, "Fed", "about", [], [])!.Flow.Cards[0].Detail);
    }

    [Fact]
    public void EveryoneButTheseLeavesThemOut()
    {
        var world = Of(P("Far Bard", 4) with { Music = true });
        var card = When(CardType.NearPlayer, ">=1", "music", "Far Bard", 10);
        card.Permanent = true;
        Assert.False(Eval.CardMatches(card, world));
    }

    [Fact]
    public void AFlowThatIsOnGetsRoomAtTheEdge()
    {
        var world = Of(P("On Edge", 16));
        var card = When(CardType.NearPlayer, ">=1", "any", "", 15);
        Assert.False(Eval.CardMatches(card, world));
        world.Loose = true;
        Assert.True(Eval.CardMatches(card, world));
    }

    // A flow turns on with the strict check and stays on with the loose one, so the loose one has to agree wherever the strict one does.
    [Theory]
    [InlineData(">=1", false)]
    [InlineData(">=1", true)]
    [InlineData("empty", false)]
    [InlineData("empty", true)]
    [InlineData("<1", false)]
    [InlineData("packed", true)]
    [InlineData("=1", false)]
    public void TheRoomAtTheEdgeNeverSwitchesAFlowStraightOff(string count, bool not)
    {
        for (var far = 1f; far < 40; far += 0.5f)
        {
            var world = Of(P("On Edge", far) with { Music = true });
            foreach (var type in new[] { CardType.Nearby, CardType.NearPlayer })
            {
                if (type == CardType.NearPlayer && count is "empty" or "packed") continue;
                var card = When(type, count, type == CardType.Nearby ? "me" : "music", "", 12);
                card.Not = not;
                world.Loose = false;
                if (!Eval.CardMatches(card, world)) continue;
                world.Loose = true;
                Assert.True(Eval.CardMatches(card, world), $"{type} {count} at {far}");
            }
        }
    }

    [Fact]
    public void CrowdsCountByDistanceAndTightness()
    {
        var world = Of(P("A A", 20), P("B B", 21), P("C C", 22), P("D D", 2) with { Party = true }, P("E E", 45));
        bool Is(string value, string option = "", int number = 0, string extra = "") => Eval.CardMatches(When(CardType.Nearby, value, option, extra, number), world);
        Assert.True(Is("=4"));
        Assert.True(Is("=1", "me", 5));
        Assert.True(Is("empty", "me|-party", 5));
        Assert.True(Is("=3", "tight", 5));
        Assert.True(Is("=2", "name", 5, "B B"));
        Assert.False(Is("=0", "name", 5, "Not Here"));
        Assert.False(Is("empty", "target", 5));
        Assert.True(Is("quiet"));
        Assert.Equal("3", Tokens.Fill("{tight}", world));
    }

    [Theory]
    [InlineData(0, "empty")]
    [InlineData(8, "quiet")]
    [InlineData(8, "few")]
    [InlineData(9, "busy")]
    [InlineData(9, "crowded")]
    [InlineData(25, "packed")]
    [InlineData(25, "crowded")]
    public void CrowdWords(int count, string word) => Assert.True(Match.Nearby(count, word));

    // ---------- places ----------

    [Fact]
    public void ASpotIsSavedAndFoundAgain()
    {
        var here = new World { LoggedIn = true, TerritoryId = 129, At = new Vector3(10.5f, 0, -3) };
        var card = When(CardType.Spot, "Pier");
        Assert.NotNull(Catalog.Missing(card));
        Spots.Save(card, here);
        Assert.Null(Catalog.Missing(card));
        Assert.Equal("129|10.5|0.0|-3.0", card.Option);
        Assert.True(Eval.CardMatches(card, here));
        Assert.False(Eval.CardMatches(card, new World { LoggedIn = true, TerritoryId = 129, At = new Vector3(40, 0, 0) }));
        Assert.False(Eval.CardMatches(card, new World { LoggedIn = true, TerritoryId = 130, At = here.At }));
        Assert.False(Spots.TryRead("129|NaN|0|0", out _, out _));
    }

    [Fact]
    public void AGardenIsOnlyYoursInYourWard()
    {
        World At(int ward) => new() { LoggedIn = true, TerritoryId = 339, Housing = new Address(Residence.House, "Mist", ward, 5, 0, false) };
        var card = When(CardType.Spot, "Garden");
        Spots.Save(card, At(3));
        Assert.True(Eval.CardMatches(card, At(3)));
        Assert.False(Eval.CardMatches(card, At(4)));
        var flow = new FlowItem { Name = "x", Cards = [card] };
        Assert.Contains(PublishForm.Make(flow, "Garden Weather", "about", [], [])!.LeftOut, l => l.Contains("Garden"));
        Assert.Equal(string.Empty, PublishForm.Make(flow, "Garden Weather", "about", [], [])!.Flow.Cards[0].Option);
    }

    [Fact]
    public void NearAThingAndNearAFishingHole()
    {
        var world = new World
        {
            LoggedIn = true, Area = "Summerford", SubArea = "Summerford Farms",
            ThingSource = () => [new Thing("Summoning Bell", "object", 4), new Thing("Aetheryte", "aetheryte", 20)],
            FishingSource = () => [new FishingHole("Rogue River", 0, 57), new FishingHole("Nym River", 12, 57)],
        };
        Assert.True(Eval.CardMatches(When(CardType.NearThing, "bell", "any"), world));
        Assert.False(Eval.CardMatches(When(CardType.NearThing, "", "aetheryte"), world));
        Assert.True(Eval.CardMatches(When(CardType.NearThing, "", "aetheryte", number: 25), world));
        Assert.True(Eval.CardMatches(When(CardType.FishingHole), world));
        Assert.False(Eval.CardMatches(When(CardType.FishingHole, "Nym"), world));
        Assert.True(Eval.CardMatches(When(CardType.FishingHole, "Nym", number: 15), world));
        Assert.True(Eval.CardMatches(When(CardType.Area, "farms"), world));
        Assert.Equal("Rogue River in Summerford Farms", Tokens.Fill("{fishingspot} in {area}", world));
    }

    [Fact]
    public void MapPicturesTurnIntoZonePositions()
    {
        Assert.Equal(new Vector2(0, 0), Spots.OnMap(1024, 1024, 100, 0, 0));
        Assert.Equal(new Vector2(100, -50), Spots.OnMap(1224, 924, 200, 0, 0));
        Assert.Equal(new Vector2(-10, 5), Spots.OnMap(1024, 1024, 100, 10, -5));
    }

    // ---------- minions and players ----------

    [Fact]
    public void MinionCards()
    {
        var world = new World { LoggedIn = true, Minion = "Wayward Hatchling" };
        Assert.True(Eval.CardMatches(When(CardType.MinionOut, "any"), world));
        Assert.True(Eval.CardMatches(When(CardType.MinionOut, "hatchling"), world));
        Assert.False(Eval.CardMatches(When(CardType.MinionOut, "none"), world));
        Assert.NotNull(Catalog.Missing(new Card { Section = Section.Do, Type = CardType.Minion, Option = "summon" }));
        Assert.Null(Catalog.Missing(new Card { Section = Section.Do, Type = CardType.Minion, Option = "random" }));
    }

    [Fact]
    public void PlayerActionsFindTheirPlayer()
    {
        var world = Of(P("Shy Guy", 9) with { OnMe = true }, P("My Target", 3) with { IsTarget = true });
        PlayerActs.Found? Find(string who) => PlayerActs.Find(new Card { Option = "examine", Extra = who }, world, out _);
        Assert.Equal("My Target@Siren", Find("target")!.Key);
        Assert.Equal("Shy Guy", Find("targeter")!.Name);
        Assert.Equal("My Target", Find("near")!.Name);
        Assert.Null(Find("music"));
        Assert.Null(Find("teller"));
    }

    [Fact]
    public void APromptKeepsThePlayerItAskedAbout()
    {
        var card = new Card { Section = Section.Do, Type = CardType.PlayerAction, Option = "invite", Extra = "target" };
        Assert.True(PlayerActs.AsksFirst(PlayerActs.Key(card)));
        var ask = PlayerActs.Settle(card, PlayerActs.Find(card, Of(P("First One", 3) with { IsTarget = true }), out _)!, string.Empty);
        var later = Of(P("First One", 8), P("Second One", 3) with { IsTarget = true });
        Assert.Equal("First One", PlayerActs.Find(ask, later, out _)!.Name);
        Assert.Contains("First One", ask.Label);
        Assert.Equal(card.Id, ask.Id);
    }

    [Fact]
    public void MessagesAndRequestsAskFirst()
    {
        foreach (var key in new[] { "tell", "invite", "friend", "meld", "blacklist" }) Assert.True(PlayerActs.AsksFirst(key));
        foreach (var key in new[] { "examine", "plate", "emote", "face", "target", "focus", "mark" }) Assert.False(PlayerActs.AsksFirst(key));
        Assert.Null(PlayerActs.Command("mark", "attack1 <me>"));
        Assert.Equal("/marking attack1 <t>", PlayerActs.Command("mark", "Attack1"));
    }

    [Fact]
    public void PublishTakesNamesOutOfTheNewCards()
    {
        var flow = new FlowItem
        {
            Name = "Quiet Bard",
            Cards =
            [
                When(CardType.NearPlayer, ">=1", "music", "Loud Bard", 30),
                When(CardType.Nearby, ">=5", "name", "Loud Bard", 10),
                new Card { Section = Section.Do, Type = CardType.PlayerAction, Option = "tell", Extra = "teller", Value = "Busy raiding tonight" },
                new Card { Section = Section.Do, Type = CardType.PlayerAction, Option = "emote", Extra = "targeter", Value = "Wave" },
            ],
        };
        var draft = PublishForm.Make(flow, "Quiet Bard", "about", [], [])!;
        Assert.DoesNotContain("Loud Bard", Share.One(draft.Flow));
        Assert.Equal(2, draft.LeftOut.Count);
        Assert.Single(draft.Typed);
        Assert.Equal("Wave", draft.Flow.Cards[3].Value);
        Assert.False(draft.Flow.Cards[3].Off);
    }
}
