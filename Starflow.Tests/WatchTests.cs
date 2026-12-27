using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Watch, plugin events piece by piece, and the cards that read what plugins show.
[Collection("Eval hooks")]
public class WatchTests
{
    private static readonly DateTime At = new(2026, 1, 1, 12, 0, 0);

    [Fact]
    public void TheSameThingInARowIsOneLine()
    {
        var log = new WatchLog();
        log.Add(WatchSource.Event, "Foo", "Foo.Done", ["1"], At);
        log.Add(WatchSource.Event, "Foo", "Foo.Done", ["1"], At.AddSeconds(1));
        log.Add(WatchSource.Event, "Foo", "Foo.Done", ["2"], At.AddSeconds(2));
        Assert.Equal([2, 1], log.Lines().Select(l => l.Times));
    }

    [Fact]
    public void OneThatSaysTooMuchIsLeftOut()
    {
        var log = new WatchLog();
        log.Add(WatchSource.Event, "Foo", "Foo.Done", ["x"], At);
        for (var i = 0; i <= WatchLog.LoudAt; i++) log.Add(WatchSource.Event, "Foo", "Foo.Tick", [i.ToString()], At.AddMilliseconds(i * 10));
        Assert.Equal(["Foo.Done"], log.Lines().Select(l => l.Name));
        Assert.Equal(["Foo.Tick"], log.Loud());
        log.Clear();
        Assert.Empty(log.Loud());
    }

    [Fact]
    public void ALineBecomesTheCardThatCatchesTheNextOne()
    {
        Card Make(WatchSource source, string name, string said) => WatchLog.Make(new WatchLine(At, source, "Foo", name, [said]), Section.When);
        Assert.Equal((CardType.PluginEvent, "Foo.Done"), (Make(WatchSource.Event, "Foo.Done", "1").Type, Make(WatchSource.Event, "Foo.Done", "1").Value));
        Assert.Equal("=Busy", Make(WatchSource.InfoBar, "Foo", "Busy").Option);
        Assert.Equal((WatchLog.ChatPlugin, "Hello"), (Make(WatchSource.Chat, "chat", "Hello").Option, Make(WatchSource.Chat, "chat", "Hello").Value));
        Assert.Equal("quest", Make(WatchSource.Screen, "quest", "Hello").Option);
        Assert.Equal("###Foo", Make(WatchSource.Window, "Foo 1.2###Foo", "opened").Value);
        Assert.All(Enum.GetValues<WatchSource>(), s => Assert.Null(Catalog.Missing(Make(s, "Foo", "x"))));
    }

    [Fact]
    public void EachPieceOfAnEventCanBeAsked()
    {
        var old = Eval.PluginEvent;
        try
        {
            Eval.PluginEvent = _ => new PluginHeard(1, "Ann Ash@Gilgamesh | 12", "Ann Ash@Gilgamesh", "12");
            var card = new Card { Section = Section.When, Type = CardType.PluginEvent, Value = "Foo.Done", Number = 5 };
            var world = new World();
            bool Fits(string pieces) { card.Extra = pieces; return Eval.CardMatches(card, world); }
            Assert.True(Fits(""));
            Assert.True(Fits("\n>=10"));
            Assert.True(Fits("ann\n=12"));
            Assert.False(Fits("\n<10"));
            Assert.False(Fits("\n\nmore"));

            card.Extra = "";
            var flow = new FlowItem { Cards = [card] };
            Assert.Equal("Ann Ash@Gilgamesh", Subject.Of(flow, world));
            world.Said = Subject.Said(flow, world);
            Assert.Equal("Ann Ash@Gilgamesh, 12 / 12 / ", Tokens.Fill("{event} / {event2} / {event3}", world));
        }
        finally { Eval.PluginEvent = old; }
    }

    [Theory]
    [InlineData("Ann Ash", true)]
    [InlineData("Y'shtola Rhul@Gilgamesh", true)]
    [InlineData("Crafting", false)]
    [InlineData("Done with it", false)]
    [InlineData("12", false)]
    public void KnowsAPlayerWhenItSeesOne(string piece, bool player) => Assert.Equal(player, Subject.NameIn([piece]) is not null);

    [Fact]
    public void KnownEventsAreNamedOnceEach()
    {
        Assert.Equal(EventNames.Known.Length, EventNames.Known.Select(k => k.Name).Distinct().Count());
        Assert.All(EventNames.Known, k => Assert.True(k.Label.Length <= EventNames.NameMax && (k.Sends is null || k.Sends.Length == k.Pieces.Length), k.Name));
        Assert.Equal("Turn-In Started", EventNames.Label("Deliveroo.TurnInStarted"));
        Assert.Equal("Piece 2", EventNames.Piece("Foo.Done", 1));
        var old = EventNames.Mine;
        try
        {
            EventNames.Mine = n => n == "Foo.Done" ? "Bell Is Done" : null;
            Assert.Equal("Bell Is Done 5s", new Card { Type = CardType.PluginEvent, Value = "Foo.Done", Number = 5 }.Described);
        }
        finally { EventNames.Mine = old; }
    }

    [Fact]
    public void AnAnswerIsNewForAWhile()
    {
        var watch = new AnswerWatch();
        Assert.Null(watch.Ago("a", "1", 0));
        Assert.Null(watch.Ago("a", "1", 1000));
        Assert.Equal(0, watch.Ago("a", "2", 2000));
        Assert.Equal(3, watch.Ago("a", "2", 5000));
        // Nobody asked for a long time, so this is a new start.
        Assert.Null(watch.Ago("a", "3", 5000 + AnswerWatch.Stale + 1));
    }

    [Fact]
    public void ACardCanWaitForADifferentAnswer()
    {
        var (answer, changed) = (Eval.PluginAnswer, Eval.AnswerChanged);
        try
        {
            Eval.PluginAnswer = _ => "Crafting";
            Eval.AnswerChanged = (_, _) => 3;
            var card = new Card { Type = CardType.PluginRead, Value = "Foo.GetState", Detail = PluginWhenCards.Changed, Number = 5 };
            Assert.True(Eval.CardMatches(card, new World()));
            card.Option = "=Idle";
            Assert.False(Eval.CardMatches(card, new World()));
            card.Option = "=Crafting";
            Assert.True(Eval.CardMatches(card, new World()));
            Eval.AnswerChanged = (_, _) => null;
            Assert.False(Eval.CardMatches(card, new World()));
        }
        finally { (Eval.PluginAnswer, Eval.AnswerChanged) = (answer, changed); }
    }

    [Fact]
    public void WindowsAreFoundByTitleOrByTheirFixedPart()
    {
        string[] open = ["AutoRetainer 4.5###AutoRetainer", "Glamourer v1##main"];
        Assert.True(PluginWindowNames.Open(open, "###AutoRetainer"));
        Assert.True(PluginWindowNames.Open(open, "glamourer"));
        Assert.True(PluginWindowNames.Open(open, "Penumbra | auto"));
        Assert.False(PluginWindowNames.Open(open, "main"));
        Assert.Equal("Glamourer v1", PluginWindowNames.Stable(open[1]));
    }

    [Fact]
    public void AMessageOnScreenGoesByKindAndWords()
    {
        var world = new World { Happened = [new Moment(Moments.Screen, "quest", "Quest accepted: Seeds", 2)] };
        bool Fits(string kind, string words) => Eval.CardMatches(new Card { Type = CardType.OnScreen, Option = kind, Value = words, Number = 5 }, world);
        Assert.True(Fits("any", "") && Fits("quest", "accepted"));
        Assert.False(Fits("error", "") || Fits("any", "failed"));
        Assert.Empty(Feed.Latest(world));
    }

    [Fact]
    public void AnEventNobodyHearsIsKnownFromTheFile()
    {
        var gate = new Dictionary<string, IpcShape> { ["Foo.Done"] = new("FooPlugin", [typeof(string), typeof(int)], typeof(object)), ["Foo.Odd"] = new("FooPlugin", [typeof(object)], typeof(object)) };
        Assert.True(IpcBook.Said("Foo.Done", gate["Foo.Done"]).Listenable);
        Assert.Contains("FooPlugin", IpcBook.Said("Foo.Done", gate["Foo.Done"]).Owners);
        Assert.False(IpcBook.Said("Foo.Odd", gate["Foo.Odd"]).Listenable);
        Assert.False(IpcBook.Said("Foo.New", null).Listenable);
        Assert.Equal(IpcKind.Event, ShareMemory.FromFile("Foo.Done", gate["Foo.Done"]).Kind);
        Assert.Equal(IpcKind.Function, ShareMemory.FromFile("Foo.IsOn", new("FooPlugin", [], typeof(bool))).Kind);
        Assert.Equal(IpcKind.Action, ShareMemory.FromFile("Foo.SetOn", new("FooPlugin", [typeof(bool)], typeof(object))).Kind);
    }

    [Fact]
    public async Task FindsTheSettingThatChanged()
    {
        var folder = Directory.CreateTempSubdirectory("starflow").FullName;
        try
        {
            var file = Path.Combine(folder, "Foo.json");
            File.WriteAllText(file, """{"Size": 3, "On": false, "Password": "a"}""");
            var finder = new SettingFinder(new PluginSettings(() => folder));
            await finder.Start(["Foo", "Bar"]);
            File.WriteAllText(file, """{"Size": 4, "On": true, "Password": "b"}""");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
            await finder.Stop(TimeSpan.Zero);
            Assert.Equal([new FoundSetting("Foo", "On", "false", "true"), new FoundSetting("Foo", "Size", "3", "4")], finder.Found);

            var memory = ShareMemory.Load(Path.Combine(folder, "shared.json"));
            memory.Keep("Foo", [new Remembered("Foo.Done", IpcKind.Event, "()")]);
            memory.Save();
            Assert.Equal("Foo.Done", ShareMemory.Load(Path.Combine(folder, "shared.json")).Of("foo").Single().Name);
        }
        finally { Directory.Delete(folder, true); }
    }
}
