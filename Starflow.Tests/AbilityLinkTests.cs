using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public class AbilityLinkTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    private static Card Ability(string whose, string names = "", string from = "")
    {
        var card = Catalog.Make(Section.When, CardType.Ability);
        (card.Option, card.Value, card.Extra) = (whose, names, from);
        return card;
    }

    private static World Saw(params AbilityLine[] lines) => new() { Abilities = [.. lines] };
    private static AbilityLine Line(string name, string who = "Ann Ash", string target = "", bool byMe = false, bool onMe = false, bool enemy = false, double age = 1) => new(name, who, target, byMe, onMe, enemy, age);

    [Fact]
    public void AnAbilityCountsForWhoeverUsedItOnWhom()
    {
        var mine = Saw(Line("Raise", "Me Myself", "Bo Birch", byMe: true));
        Assert.True(Eval.CardMatches(Ability("by-me"), mine));
        Assert.True(Eval.CardMatches(Ability("by-me", "=Raise | =Ascend"), mine));
        Assert.False(Eval.CardMatches(Ability("by-me", "=Rai"), mine));
        Assert.False(Eval.CardMatches(Ability("on-me"), mine));
        Assert.False(Eval.CardMatches(Ability("near"), mine));

        var onMe = Saw(Line("Raise", onMe: true));
        Assert.True(Eval.CardMatches(Ability("on-me", "=Raise", "Ann Ash"), onMe));
        Assert.False(Eval.CardMatches(Ability("on-me", "=Raise", "Someone Else"), onMe));
        Assert.True(Eval.CardMatches(Ability("near"), onMe));
        Assert.False(Eval.CardMatches(Ability("enemy"), onMe));
        Assert.False(Eval.CardMatches(Ability("by-me"), onMe));
        Assert.False(Eval.CardMatches(Ability("on-me"), Saw(Line("Raise", onMe: true, age: 9))));

        var enemy = Saw(Line("Bad Breath", "Morbol", onMe: true, enemy: true));
        Assert.True(Eval.CardMatches(Ability("enemy", "breath"), enemy));
        Assert.False(Eval.CardMatches(Ability("on-me"), enemy));
        Assert.False(Eval.CardMatches(Ability("near"), enemy));
    }

    [Fact]
    public void TheOtherPlayerIsWho()
    {
        FlowItem Of(Card card) => new() { Cards = [card] };
        Assert.Equal("Bo Birch", Subject.Of(Of(Ability("by-me")), Saw(Line("Raise", "Me Myself", "Bo Birch", byMe: true))));
        Assert.Equal("Ann Ash", Subject.Of(Of(Ability("on-me")), Saw(Line("Raise", onMe: true))));
        Assert.Equal(string.Empty, Subject.Of(Of(Ability("enemy")), Saw(Line("Bad Breath", "Morbol", onMe: true, enemy: true))));
        Assert.Equal(["Raise", "Bo Birch"], Subject.Said(Of(Ability("by-me")), Saw(Line("Raise", "Me Myself", "Bo Birch", byMe: true))));
    }

    [Fact]
    public void AbilitiesAreOnlyFollowedWhenNeededAndCantLeadToActions()
    {
        var flow = new FlowItem { Cards = [Ability("by-me")] };
        Assert.Equal(Tracks.Abilities, Following.For([flow]));
        Assert.True(Catalog.IsReactive(flow));
    }

    [Theory]
    [InlineData("listen https://youtu.be/abc?t=1, ok", "https://youtu.be/abc?t=1")]
    [InlineData("(www.example.com/a)", "https://www.example.com/a")]
    [InlineData("no link here.", null)]
    [InlineData("https://localhost/x", null)]
    [InlineData("http://192.168.1.1/admin", null)]
    [InlineData("https://youtube.com@bad.example/x", null)]
    [InlineData("https://example.com:8080/x", null)]
    [InlineData("file://server/share", null)]
    public void OnlyRealWebPagesCount(string text, string? url) => Assert.Equal(url, Links.In(text)?.AbsoluteUri);

    [Fact]
    public void LookalikeLettersShow() => Assert.StartsWith("xn--", Links.In("https://\u0443outube.com/x")!.IdnHost);

    [Fact]
    public void SitesCoverTheirOwnPagesOnly()
    {
        var music = Links.In("https://music.youtube.com/x")!;
        Assert.True(Links.Allowed(music, ""));
        Assert.True(Links.Allowed(music, "spotify.com | www.youtube.com"));
        Assert.True(Links.Allowed(music, "https://youtube.com/"));
        Assert.False(Links.Allowed(Links.In("https://notyoutube.com/x")!, "youtube.com"));
    }

    [Fact]
    public void ALinkWaitsForAYes()
    {
        Links.Clear();
        var card = Catalog.Make(Section.Do, CardType.OpenLink);
        var world = new World
        {
            Chat = [new ChatLine("tell", "Me Myself", "https://mine.example/", 1, true), new ChatLine("say", "Cy Cedar", "https://say.example/", 1, false),
                new ChatLine("tell", "Ann Ash", "https://ann.example/", 4, false), new ChatLine("tell", "Bo Birch", "https://bo.example/", 9, false)],
        };
        Assert.Equal("https://ann.example/", Links.Find(card, world, Now, out _)!.Url);
        world.About = "Bo Birch@Gilgamesh";
        Assert.Equal("Bo Birch", Links.Find(card, world, Now, out _)!.Who);
        card.Extra = "youtube.com";
        Assert.False(Links.Ask(card, world, Now, out var why));
        Assert.Contains("sites", why);
        card.Extra = "";
        Assert.True(Links.Ask(card, world, Now, out _));
        Assert.True(Links.Ask(card, world, Now, out _));
        Assert.Single(Links.Waiting(Now));
        Assert.Empty(Links.Waiting(Now.AddMinutes(6)));
    }

    [Fact]
    public void PublishingLeavesOutRealLinksAndNames()
    {
        var tell = Catalog.Make(Section.When, CardType.Tell);
        tell.Value = Links.InText;
        FlowItem Of(params Card[] cards) => new() { Name = "Test", Cards = [.. cards] };
        Assert.Empty(PublishForm.Private([Of(tell)]));
        tell.Value = "https://example.com/me";
        Assert.NotEmpty(PublishForm.Private([Of(tell)]));
        var link = Catalog.Make(Section.Do, CardType.OpenLink);
        (link.Option, link.Value) = (Links.Mine, "https://example.com/me");
        Assert.NotEmpty(PublishForm.Private([Of(link)]));
    }

    [Fact]
    public void ATellWithALinkSetsItOff()
    {
        var tell = Catalog.Make(Section.When, CardType.Tell);
        tell.Value = Links.InText;
        World Told(string text) => new() { Chat = [new ChatLine("tell", "Ann Ash", text, 1, false)] };
        Assert.True(Eval.CardMatches(tell, Told("try https://example.com/song")));
        Assert.False(Eval.CardMatches(tell, Told("hello")));
    }
}
