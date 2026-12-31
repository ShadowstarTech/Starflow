using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// Stands in for another plugin.
public class FakeBase
{
    private int depth = 3;
    public int Depth => depth;
}

public sealed class FakePlugin : FakeBase
{
    public FakeConfig Config { get; } = new();
    private bool running = true;
    private string? empty;
    private readonly List<int> queue = [1, 2, 3];
    private readonly FakePlugin self;
    private string apiKey = "abc";
    private readonly string hook = "https://discord.com/api/webhooks/1/x";
    public int Asked;
    public int Counter => ++Asked;

    public FakePlugin() => self = this;
    public void Set(bool on) { running = on; empty ??= null; _ = (self, apiKey, hook); }
}

// Holds what the plugin put there, with nothing to start.
public static class FakeService { public static FakeConfig? Shared; }

public enum FakeMode { Idle, Busy }

public sealed class FakeConfig
{
    public bool ShowBar { get; set; } = true;
    public FakeMode Mode;
    public string Password = "hunter2";
    public FakePoint Spot = new() { X = 2 };
}

public struct FakePoint { public int X; }

// Has something to start, so reading it could run its code.
public static class FakeStarter
{
    public static bool Started;
    static FakeStarter() => Touched = Started = true;
    public static bool Touched;
}

public class LiveTests
{
    [Fact]
    public void ReadsFieldsByName()
    {
        var plugin = new FakePlugin();
        FakeService.Shared = new FakeConfig { Mode = FakeMode.Busy };
        Assert.Equal(PluginValue.Text(true), LiveValues.Read(plugin, "running"));
        Assert.Equal(PluginValue.Text(true), LiveValues.Read(plugin, "Config/ShowBar"));
        Assert.Equal(PluginValue.Text(true), LiveValues.Read(plugin, "config/showbar"));
        Assert.Equal("2", LiveValues.Read(plugin, "Config/Spot/X"));
        Assert.Equal("3", LiveValues.Read(plugin, "depth"));
        Assert.Equal("3", LiveValues.Read(plugin, "queue/Count"));
        Assert.Equal(PluginValue.Text(FakeMode.Busy), LiveValues.Read(plugin, typeof(FakeService).FullName + ":Shared/Mode"));
        plugin.Set(false);
        Assert.Equal(PluginValue.Text(false), LiveValues.Read(plugin, "running"));
    }

    [Fact]
    public void NothingThereIsNull()
    {
        var plugin = new FakePlugin();
        foreach (var path in new[] { null, "", "gone", "Config", "Config/Gone", "running/More", "queue", "No.Such:Thing", ":", "/", "Config//" })
            Assert.Null(LiveValues.Read(plugin, path));
    }

    [Fact]
    public void RunsNoCodeOfThePlugin()
    {
        var plugin = new FakePlugin();
        Assert.Null(LiveValues.Read(plugin, "Counter"));
        LiveValues.List(plugin);
        Assert.Equal(0, plugin.Asked);
        Assert.Null(LiveValues.Read(plugin, "Starflow.Tests.FakeStarter:Started"));
        Assert.DoesNotContain(LiveValues.List(plugin), p => p.Key.Contains("FakeStarter"));
    }

    [Fact]
    public void LeavesSecretsOut()
    {
        var plugin = new FakePlugin();
        Assert.Null(LiveValues.Read(plugin, "Config/Password"));
        Assert.Null(LiveValues.Read(plugin, "apiKey"));
        Assert.Null(LiveValues.Read(plugin, "hook"));
        var list = LiveValues.List(plugin);
        Assert.DoesNotContain(list, p => p.Value.Contains("hunter2") || p.Value.Contains("webhooks") || p.Value == "abc");
    }

    [Fact]
    public void EveryRowReadsBackTheSame()
    {
        var plugin = new FakePlugin();
        var list = LiveValues.List(plugin);
        Assert.Contains(list, p => p.Key == "Config/ShowBar");
        Assert.Contains(list, p => p.Key == "Config/Spot/X");
        Assert.Contains(list, p => p.Key == "queue/Count");
        foreach (var (path, value) in list.Where(p => !p.Key.Contains(':'))) Assert.Equal(value, LiveValues.Read(plugin, path));
    }

    [Fact]
    public void PartsOfAnAnswer()
    {
        var json = "{\"Jobs\":[{\"Name\":\"WHM\",\"Level\":90},{\"Name\":\"BRD\"}],\"Token\":\"x\"}";
        Assert.Equal("BRD", AnswerParts.One(json, "Jobs/BRD/Name"));
        // An entry with a name goes by it, so its place in the list does not matter.
        Assert.Equal("90", AnswerParts.One(json, "Jobs/WHM/Level"));
        Assert.Null(AnswerParts.One(json, "Token"));
        Assert.Null(AnswerParts.One(json, "Jobs/SGE/Name"));
        Assert.Equal("4", AnswerParts.One((3, "x", 4), "2"));
        Assert.Equal("b", AnswerParts.One(new List<string> { "a", "b" }, "1"));
        Assert.Equal("2", AnswerParts.One(new List<string> { "a", "b" }, "count"));
        Assert.Equal("5", AnswerParts.One(new Dictionary<string, int> { ["Potion"] = 5 }, "Potion"));
        Assert.Equal("7", AnswerParts.One(new List<FakeRow> { new() { Id = 7 } }, "0/Id"));
        Assert.Equal("whole", AnswerParts.One("whole", null));
        Assert.Null(AnswerParts.One("whole", "0"));
        Assert.Empty(AnswerParts.Of(12));
        Assert.Empty(AnswerParts.Of("plain"));
        Assert.Empty(AnswerParts.Of(null));
    }

    public sealed class FakeRow { public int Id { get; init; } }

    [Fact]
    public void LiveCardNeedsAnAnswer()
    {
        var card = new Card { Type = CardType.PluginLive, Value = "Some", Extra = "Config/On", Option = "on", Not = true };
        try
        {
            Eval.PluginAnswer = _ => null;
            Assert.False(Eval.CardMatches(card, new World()));
            Eval.PluginAnswer = _ => "false";
            Assert.True(Eval.CardMatches(card, new World()));
            card.Not = false;
            Assert.False(Eval.CardMatches(card, new World()));
        }
        finally { Eval.PluginAnswer = _ => null; }
        Assert.Contains("On", CardTable.Find(CardType.PluginLive)!.Chip!(card));
        Assert.Equal("value", CardTable.Find(CardType.PluginLive)!.Gap!(new Card { Type = CardType.PluginLive, Value = "Some" }));
    }

    [Fact]
    public void PluginTextInTokens()
    {
        try
        {
            Eval.LiveText = (plugin, path) => $"{plugin}+{path}";
            Eval.AskedText = (name, part) => part.Length > 0 ? null : name;
            var world = new World { Said = ["{\"Who\":\"Me\"}", "two"] };
            Assert.Equal("some+some.type:config/on", Tokens.Fill("{live:Some/Some.Type:Config/On}", world).ToLowerInvariant());
            Assert.Equal("some.isbusy", Tokens.Fill("{ask:Some.IsBusy}", world).ToLowerInvariant());
            Assert.Equal("none", Tokens.Fill("{ask:Some.List/0/Name|none}", world));
            Assert.Equal("Me", Tokens.Fill("{event1/Who}", world));
            Assert.Equal("two", Tokens.Fill("{event2}", world));
            Assert.Equal("", Tokens.Fill("{event2/Who}", world));
        }
        finally { Eval.LiveText = (_, _) => null; Eval.AskedText = (_, _) => null; }
    }

    [Fact]
    public void PausesNeedAFeatureAndHoldNoSlot()
    {
        foreach (var key in new[] { "yesalready-rest", "pandora-rest" })
        {
            var card = new Card { Section = Section.Do, Type = CardType.PluginControl, Option = key, Number = 30 };
            Assert.Equal("feature name", Catalog.Missing(card));
            card.Value = "Auto Thing";
            Assert.Null(Catalog.Missing(card));
            Assert.Null(Engine.ControlSlot(card));
            Assert.Contains("Pause Auto Thing", card.Label);
        }
    }

    [Fact]
    public void LinesAndCommandsOnTheBar()
    {
        var all = new List<QuickButton>();
        Assert.True(QuickButtons.AddLine(all, "Zone", "{zone}"));
        Assert.False(QuickButtons.AddLine(all, "Again", "{zone}"));
        all.Add(new QuickButton { Act = QuickButtons.Command, Target = "/wave" });
        all.Add(new QuickButton { Act = QuickButtons.Command, Target = "wave" });
        all.Add(new QuickButton { Act = QuickButtons.Command, Target = "{chatmessage}" });
        Assert.Equal(["{zone}", "/wave"], QuickButtons.Shown(all, []).Select(q => q.Target));
        Assert.NotNull(QuickButtons.Problem(new QuickButton { Act = QuickButtons.Command, Target = "/{zone}" }));
        // A flow never lands on a line or a command.
        QuickButtons.Set(all, "/wave", QuickButtons.Run);
        Assert.Equal(5, all.Count);
        QuickButtons.Repath(all, "Raid", "Raids");
        Assert.Equal(5, all.Count);
    }

    [Fact]
    public void PlayersGoOnAndOffAList()
    {
        var list = new SavedList { Name = "Friends", Kind = SavedLists.Players, Values = ["=Ann Ash"] };
        var card = new Card { Type = CardType.Tell };
        SavedLists.Use(card, list, ListField.Extra);
        var flow = new FlowItem { Cards = [card] };
        Assert.True(SavedLists.Switch([flow], list, "Bo Birch@Gilgamesh"));
        Assert.Equal("=Ann Ash|=Bo Birch", card.Extra);
        Assert.True(SavedLists.Holds(list, "bo birch"));
        Assert.False(SavedLists.Switch([flow], list, "Ann Ash"));
        Assert.False(SavedLists.Switch([flow], list, "Bo Birch"));
        // Emptied means nobody, not anyone.
        Assert.True(SavedLists.FitsNothing(card, ListField.Extra));
        Assert.Single(SavedLists.OfPlayers([list, new SavedList { Kind = CardType.Zone }]));
    }
}
