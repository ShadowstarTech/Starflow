using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class VenueTests
{
    // A Tuesday.
    private static readonly DateTime Tuesday = new(2026, 12, 29);

    private static OpenTime Open(int from, int to, params DayOfWeek[] days)
    {
        var time = new OpenTime { From = from * 60, To = to * 60 };
        foreach (var day in days) time.Set(day, true);
        return time;
    }

    [Fact]
    public void HoursRunPastMidnightAndJoinUp()
    {
        List<OpenTime> hours = [Open(20, 2, DayOfWeek.Tuesday), Open(2, 3, DayOfWeek.Wednesday)];
        bool Is(double hour, string what) => OpenHours.Is(hours, Tuesday.AddHours(hour), what, 30);
        Assert.True(Is(20, OpenHours.Open));
        Assert.True(Is(25, OpenHours.Open));
        // The next opening starts as this one ends, so it isn't closing at two.
        Assert.False(Is(25.75, OpenHours.Closing));
        Assert.True(Is(26.75, OpenHours.Closing));
        Assert.True(Is(27, OpenHours.Closed));
        Assert.True(Is(19.5, OpenHours.Soon));
        Assert.False(Is(19, OpenHours.Soon));
        Assert.Equal("Opens today 20:00", OpenHours.Say(hours, Tuesday.AddHours(12)));
        Assert.Equal("Open until 03:00", OpenHours.Say(hours, Tuesday.AddHours(21)));
        Assert.Equal("Opens Tue 20:00", OpenHours.Say(hours, Tuesday.AddDays(1).AddHours(12)));
        Assert.All(OpenHours.Keys, key => Assert.False(OpenHours.Is([], Tuesday, key, 30)));
        Assert.All(OpenHours.Keys, key => Assert.False(OpenHours.Is([new OpenTime()], Tuesday, key, 30)));
    }

    [Fact]
    public void ReadyMadeCommandsKnowTheirWayBack()
    {
        Assert.True(PopularCommands.Unfilled("/splatoon enable NAME"));
        Assert.False(PopularCommands.Unfilled("/splatoon enable Arena"));
        Assert.Equal("/splatoon disable My Arena", PopularCommands.BackFor("/splatoon enable My Arena"));
        Assert.Equal("/umbra-toolbar-profile NAME", PopularCommands.BackFor("/umbra-toolbar-profile Raid"));
        Assert.Equal("/petname clear minion", PopularCommands.BackFor("/petname set minion \"Biscuit\""));
        Assert.Equal("/enabletts", PopularCommands.BackFor("/disabletts"));
        Assert.Null(PopularCommands.BackFor("/canceltts"));
        Assert.Null(PopularCommands.BackFor("/echo hi"));
        Assert.Contains("NAME", Catalog.Missing(new Card { Section = Section.Do, Type = CardType.Command, Value = "/tweaks enable NAME" }));
        Assert.All(PopularCommands.All, p => Assert.False(Catalog.IsCombatCommand(p.Command)));
    }

    [Fact]
    public void TheDoorCountsEachPlayerOnce()
    {
        var door = new DoorCount();
        door.See(["Ann Ash", "Bo Cat"], Tuesday);
        door.See(["Bo Cat"], Tuesday.AddMinutes(1));
        door.See(["Bo Cat", "Cy Dee"], Tuesday.AddMinutes(2));
        Assert.Equal((3, 2, 2), (door.Came, door.Most, door.Inside));
        door.See(["Ann Ash"], Tuesday.AddHours(5));
        Assert.Equal((1, 1, 1), (door.Came, door.Most, door.Inside));
    }

    [Fact]
    public void GreetingGoesOneByOneAndOnceANight()
    {
        var greets = new Greets();
        string? Next(double at, params string[] near) => greets.Next("card", near, 10, Tuesday.AddSeconds(at));
        Assert.Equal("Ann Ash", Next(0, "Ann Ash", "Bo Cat"));
        greets.Mark("card", "Ann Ash", Tuesday);
        Assert.Equal("Ann Ash", Next(9, "Bo Cat"));
        Assert.Null(Next(11, "Bo Cat"));
        Assert.Equal("Bo Cat", Next(13, "Ann Ash", "Bo Cat"));
        greets.Mark("card", "Bo Cat", Tuesday.AddSeconds(13));
        Assert.Null(Next(60, "Ann Ash", "Bo Cat"));
        Assert.Equal("Ann Ash", Next(7 * 3600, "Ann Ash"));
        // Another card has its own list.
        Assert.Equal("Ann Ash", greets.Next("other", ["Ann Ash"], 10, Tuesday.AddSeconds(60)));
    }

    [Fact]
    public void TheSetListMovesAlongAndEnds()
    {
        var list = new SetList();
        Assert.False(list.Step(SetList.Next, Tuesday));
        list.Add("One\r\n\r\nTwo\nThree");
        Assert.Equal(3, list.Songs.Count);
        Assert.True(list.Step(SetList.Next, Tuesday));
        Assert.Equal(("One", "Two"), (list.Song, list.After));
        list.Step(SetList.Next, Tuesday);
        list.Move(1, -1);
        Assert.Equal(("Two", "One"), (list.Song, list.After));
        list.Remove(1);
        Assert.Equal(("Two", "Three"), (list.Song, list.After));
        list.Step(SetList.Next, Tuesday);
        Assert.Equal(("Three", ""), (list.Song, list.After));
        list.Step(SetList.Next, Tuesday);
        Assert.False(list.On);
        list.Step(SetList.Start, Tuesday);
        list.Step(SetList.Back, Tuesday);
        Assert.Equal("Two", list.Song);
    }

    [Fact]
    public void SongChangeAndTokensFollowTheList()
    {
        var card = new Card { Section = Section.When, Type = CardType.SongChange, Number = 5 };
        var book = new VenueBook { Songs = new SetList { Songs = ["One", "Two"], At = 0, Changed = Tuesday.AddSeconds(1).ToUniversalTime() } };
        Assert.True(Eval.CardMatches(card, new World { Now = Tuesday.AddSeconds(4), Venue = book }));
        Assert.False(Eval.CardMatches(card, new World { Now = Tuesday.AddSeconds(9), Venue = book }));
        Assert.Equal("One, then Two", Tokens.Fill("{song}, then {nextsong}", new World { Venue = book }));
    }

    [Fact]
    public void RegularsAreFoundByNameAndWorld()
    {
        List<Regular> all = [new() { Name = "Ann Ash", Note = "Tea" }, new() { Name = "Bo Cat@Gilgamesh", Note = "Corner table" }];
        Assert.Equal("Tea", Regulars.Find(all, "Ann Ash@Cactuar")?.Note);
        Assert.Equal("Corner table", Regulars.Find(all, "Bo Cat@Gilgamesh")?.Note);
        Assert.Equal("Corner table", Regulars.Find(all, "Bo Cat")?.Note);
        Assert.Null(Regulars.Find(all, "Bo Cat@Cactuar"));
        Assert.False(Regulars.Add(all, "ann ash"));
        Assert.True(Regulars.Add(all, " Cy Dee "));
        var world = new World
        {
            Venue = new VenueBook { Regulars = all },
            People = [new Person("Ann Ash", "Cactuar", 1, Vector3.Zero, 9) { Regular = true }, new Person("Di Elm", "Cactuar", 2, Vector3.Zero, 3)],
        };
        Assert.Equal("Ann Ash: Tea", Tokens.Fill("{regular}: {regularnote}", world));
        var near = new Card { Section = Section.When, Type = CardType.NearPlayer, Value = ">=1", Option = "any|regulars", Number = 10 };
        Assert.True(Eval.CardMatches(near, world));
        near.Number = 5;
        Assert.False(Eval.CardMatches(near, world));
        world.About = "Bo Cat@Gilgamesh";
        Assert.Equal("Bo: Corner table", Tokens.Fill("{whofirst}: {regularnote}", world));
    }

    [Fact]
    public void ASceneIsOneFlowAndOnlyOneIsOn()
    {
        var one = Scenes.Make("Cozy", ["music", "walk"]);
        var two = Scenes.Make(null, ["status"]);
        Assert.Equal([CardType.State, CardType.Setting, CardType.Walk], one.Cards.Select(c => c.Type));
        Assert.Empty(Catalog.Missing(one));
        Assert.All(Scenes.Parts, p => Assert.NotNull(CardTable.Find(p.Make().Type)));
        var was = new HashSet<string>();
        List<FlowItem> flows = [one, two, new FlowItem { Enabled = true }];
        one.Enabled = true;
        Assert.False(Scenes.Settle(flows, [Scenes.Folder], was));
        two.Enabled = true;
        Assert.True(Scenes.Settle(flows, [Scenes.Folder], was));
        Assert.Equal((false, true, true), (one.Enabled, two.Enabled, flows[2].Enabled));
        one.Enabled = true;
        Assert.True(Scenes.Settle(flows, [Scenes.Folder], was));
        Assert.Equal((true, false), (one.Enabled, two.Enabled));
    }
}
