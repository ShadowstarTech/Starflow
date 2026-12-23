using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class PluginValueTests
{
    [Theory]
    [InlineData("true", "", true)]
    [InlineData("false", "", false)]
    [InlineData("0", "", false)]
    [InlineData("3", "", true)]
    [InlineData("", "", false)]
    [InlineData("true", "on", true)]
    [InlineData("false", "off", true)]
    [InlineData("1", "on", true)]
    [InlineData("true", "off", false)]
    [InlineData("12", ">=10", true)]
    [InlineData("12", "<10", false)]
    [InlineData("0.5", "<0.75", true)]
    [InlineData("-3", "-5-0", true)]
    [InlineData("7", "1-4", false)]
    [InlineData("7", "7", true)]
    [InlineData("70", "7", false)]
    [InlineData("busy", ">=1", false)]
    [InlineData("Running", "=running", true)]
    [InlineData("Running", "=run", false)]
    [InlineData("Running", "run", true)]
    [InlineData("Running", "!=Idle", true)]
    [InlineData("a, b, c", "b | z", true)]
    [InlineData("Profile 12", "/^Profile \\d+$/", true)]
    public void Compares(string value, string want, bool expected) => Assert.Equal(expected, PluginValue.Matches(value, want));

    [Fact]
    public void ValuesBecomeText()
    {
        Assert.Equal("true", PluginValue.Text(true));
        Assert.Equal("1.5", PluginValue.Text(1.5f));
        Assert.Equal("", PluginValue.Text(null));
        Assert.Equal("a, b", PluginValue.Text(new List<string> { "a", "b" }));
        Assert.Equal("x=1", PluginValue.Text(new Dictionary<string, int> { ["x"] = 1 }));
        Assert.Equal("2 / ok", PluginValue.Text((2, "ok")));
    }

    [Fact]
    public void TextBecomesValues()
    {
        Assert.True(PluginValue.TryParse(typeof(bool), "on", null, out var on, out _));
        Assert.Equal(true, on);
        Assert.True(PluginValue.TryParse(typeof(int?), " ", null, out var none, out _));
        Assert.Null(none);
        Assert.True(PluginValue.TryParse(typeof(byte), "Fast", new Dictionary<string, long> { ["Fast"] = 2 }, out var fast, out _));
        Assert.Equal((byte)2, fast);
        Assert.False(PluginValue.TryParse(typeof(byte), "300", null, out _, out var error));
        Assert.Contains("300", error);
        Assert.False(PluginValue.TryParse(typeof(bool), "maybe", null, out _, out _));
    }

    [Fact]
    public void ArgsKeepTheirPlaces()
    {
        Assert.Equal(["a", "", "c"], PluginValue.SplitArgs(PluginValue.JoinArgs(["a", "", "c"]), 3));
        Assert.Equal(["a", ""], PluginValue.SplitArgs("a", 2));
    }
}

public class OwnCommandTests
{
    [Theory]
    [InlineData("/fl", true)]
    [InlineData(" /FL stop Busy", true)]
    [InlineData("/flow now", true)]
    [InlineData("/starflow", true)]
    [InlineData("/sf", false)]
    [InlineData("/stretch", false)]
    [InlineData("/flowers", false)]
    [InlineData("", false)]
    public void KnowsItsOwnCommands(string command, bool own) => Assert.Equal(own, OwnCommands.Is(command));
}

public class IpcNameTests
{
    [Theory]
    [InlineData("AutoRetainer.PluginState.IsBusy", true)]
    [InlineData("vnavmesh.SimpleMove.PathfindInProgress", true)]
    [InlineData("Penumbra.GetMods.V5", true)]
    [InlineData("PandorasBox.GetFeatureEnabled", true)]
    [InlineData("PandorasBox.SetFeatureEnabled", false)]
    [InlineData("vnavmesh.Nav.Reload", false)]
    [InlineData("Foo.StartIfReady", false)]
    [InlineData("Foo.IslandTrip", false)]
    [InlineData("Foo.BuyThings", false)]
    public void KnowsWhichOnlyRead(string name, bool reads) => Assert.Equal(reads, IpcNames.Reads(name));

    [Theory]
    [InlineData("A.SetSuppressed", "A.GetSuppressed", true)]
    [InlineData("A.SetPluginEnabled", "A.IsPluginEnabled", true)]
    [InlineData("A.SetSuppressed", "B.GetSuppressed", false)]
    [InlineData("A.SetSuppressed", "A.GetOther", false)]
    [InlineData("A.Settings", "A.Settings", false)]
    public void PairsSettersWithGetters(string set, string get, bool pair) => Assert.Equal(pair, IpcNames.Pairs(set, get));
}

public class IpcBookTests
{
    private enum Mode : byte { Slow = 0, Fast = 2 }

    private sealed class Channel
    {
        public Delegate? Func { get; set; }
        public Delegate? Action { get; set; }
        public IReadOnlyList<Delegate> Subscriptions { get; set; } = [];
    }

    private sealed class Gate(Dictionary<string, Channel> gates)
    {
        public Dictionary<string, Channel> Gates { get; } = gates;
    }

    private static IpcBook Book() => new(() => new Gate(new Dictionary<string, Channel>
    {
        ["Foo.GetMode"] = new() { Func = new Func<string, Mode>(who => Mode.Fast) },
        ["Foo.SetMode"] = new() { Action = new Action<string, Mode>((who, mode) => { }) },
        ["Foo.Place"] = new() { Action = new Action<List<int>>(spots => { }) },
        ["Foo.Changed"] = new() { Subscriptions = [new Action<string, int>((what, n) => { })] },
        ["Foo.Quiet"] = new(),
    }), (_, _) => null);

    [Fact]
    public void ListsWhatIsShared()
    {
        var all = Book().All();
        Assert.Equal(["Foo.Changed", "Foo.GetMode", "Foo.Place", "Foo.SetMode"], all.Select(e => e.Name));
        var get = all.Single(e => e.Name == "Foo.GetMode");
        Assert.Equal("(text who) -> Mode", get.Signature);
        Assert.True(get.Reads);
        Assert.Contains("Foo", get.Owners);
        Assert.Equal(2, get.Returns!.Choices!["fast"]);
        var place = all.Single(e => e.Name == "Foo.Place");
        Assert.False(place.Callable);
        Assert.Contains("List<number>", place.WhyNot);
        Assert.True(all.Single(e => e.Kind == IpcKind.Event).Listenable);
    }

    [Fact]
    public void FindsTheReadBack()
    {
        var book = Book();
        Assert.Equal("Foo.GetMode", book.Getter(book.Find("Foo.SetMode")!)?.Name);
        Assert.Null(book.Find("Foo.Missing"));
        Assert.Null(book.Find("Foo.Changed"));
        Assert.NotNull(book.Find("Foo.Changed", true));
    }

    [Fact]
    public void AChangedRegistryIsEmptyNotACrash()
    {
        var book = new IpcBook(() => new object(), (_, _) => null);
        Assert.Empty(book.All());
        Assert.False(book.Available);
    }
}

public class PluginSettingTests
{
    private static Dictionary<string, string> Read(string json)
    {
        var list = new List<KeyValuePair<string, string>>();
        PluginSettings.Leaves(json, string.Empty, list);
        return list.ToDictionary(p => p.Key, p => p.Value);
    }

    [Fact]
    public void ReadsPathsAndSkipsSecrets()
    {
        var all = Read("""
            { "$type": "X", "General": { "Enabled": true, "Speed": 1.5, "Author": "me" }, "ApiKey": "abc", "DiscordWebhook": "x",
              "Hook": "https://discord.com/api/webhooks/1/2", "Loops": [ { "Name": "A/B", "On": false }, { "Name": "C" } ], "Nums": [ 4, 5 ],
              "Typed": { "$type": "List", "$values": [ 9 ] }, }
            """);
        Assert.Equal("true", all["General/Enabled"]);
        Assert.Equal("1.5", all["General/Speed"]);
        Assert.Equal("me", all["General/Author"]);
        Assert.Equal("false", all["Loops/A_B/On"]);
        Assert.Equal("5", all["Nums/1"]);
        Assert.Equal("9", all["Typed/0"]);
        Assert.DoesNotContain(all.Keys, k => k is "ApiKey" or "DiscordWebhook" or "Hook" || k.Contains('$'));
    }
}

public class PluginCardTests
{
    [Fact]
    public void PluginStateReadsOnOffAndMissing()
    {
        var old = Eval.PluginFind;
        try
        {
            Eval.PluginFind = name => name == "Foo" ? new PluginInfo("Foo Bar", "Foo", false) { Outdated = true } : null;
            bool Is(string plugin, string option) => Eval.CardMatches(new Card { Type = CardType.Plugin, Value = plugin, Option = option }, new World());
            Assert.True(Is("Foo", "off"));
            Assert.True(Is("Foo", "installed"));
            Assert.True(Is("Foo", "outdated"));
            Assert.False(Is("Foo", "missing"));
            Assert.True(Is("Nope", "missing"));
            Assert.False(Is("Nope", "off"));
        }
        finally { Eval.PluginFind = old; }
    }

    [Fact]
    public void NoAnswerIsNoMatchEitherWay()
    {
        var old = Eval.PluginAnswer;
        try
        {
            var card = new Card { Type = CardType.PluginRead, Value = "Foo.IsBusy", Not = true };
            Eval.PluginAnswer = _ => null;
            Assert.False(Eval.CardMatches(card, new World()));
            Eval.PluginAnswer = _ => "false";
            Assert.True(Eval.CardMatches(card, new World()));
            card.Not = false;
            Assert.False(Eval.CardMatches(card, new World()));
        }
        finally { Eval.PluginAnswer = old; }
    }

    [Fact]
    public void EventsStayTrueForAWhile()
    {
        var old = Eval.PluginEvent;
        try
        {
            var card = new Card { Type = CardType.PluginEvent, Value = "Foo.Done", Number = 5, Option = "craft" };
            Eval.PluginEvent = _ => new PluginHeard(2, "Crafting | 3");
            Assert.True(Eval.CardMatches(card, new World()));
            Eval.PluginEvent = _ => new PluginHeard(9, "Crafting | 3");
            Assert.False(Eval.CardMatches(card, new World()));
            Eval.PluginEvent = _ => null;
            Assert.False(Eval.CardMatches(card, new World()));
        }
        finally { Eval.PluginEvent = old; }
    }

    [Fact]
    public void LabelsAndGapsReadWell()
    {
        Assert.Equal("plugin Foo off", new Card { Type = CardType.Plugin, Value = "Foo", Option = "off" }.Label);
        Assert.Equal("AutoRetainer IsBusy on", new Card { Type = CardType.PluginRead, Value = "AutoRetainer.PluginState.IsBusy" }.Label);
        Assert.Equal("Foo Enabled off", new Card { Type = CardType.PluginSetting, Value = "Foo", Extra = "General/Enabled", Option = "off" }.Label);
        Assert.Equal("Foo SetMode(me, Fast)", new Card { Type = CardType.PluginCall, Value = "Foo.SetMode", Extra = "me\nFast" }.Label);
        Assert.Equal("setting", Catalog.Missing(new Card { Type = CardType.PluginSetting, Value = "Foo" }));
        Assert.Equal("plugin function", Catalog.Missing(new Card { Type = CardType.PluginCall }));
        Assert.Null(Catalog.Missing(new Card { Type = CardType.PluginEvent, Value = "Foo.Done" }));
    }

    [Fact]
    public void OnlyCardsWithAReadBackHoldASlot()
    {
        Assert.False(CardType.IsSlotted(new Card { Type = CardType.PluginCall, Value = "Foo.Go" }));
        Assert.True(CardType.IsSlotted(new Card { Type = CardType.PluginCall, Value = "Foo.SetMode", Option = "Foo.GetMode" }));
        Assert.False(CardType.IsSlotted(new Card { Type = CardType.PluginControl, Option = "yesalready-pause" }));
        Assert.True(CardType.IsSlotted(new Card { Type = CardType.PluginControl, Option = "yesalready" }));
    }

    [Fact]
    public void ReactiveFlowsHoldOffOnCombatPlugins()
    {
        var flow = new FlowItem();
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Vitals, Option = "hp", Extra = "me", Value = "<50%" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.PluginCall, Value = "WrathCombo.SetAutoRotationState", Extra = "on" });
        Assert.Contains(Catalog.Missing(flow), m => m.Contains("combat plugin"));
        flow.Cards[1].Value = "AutoRetainer.SetSuppressed";
        Assert.Empty(Catalog.Missing(flow));
    }

    [Fact]
    public void ShareCodesCarryEveryValue()
    {
        var flow = new FlowItem { Name = "x" };
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.PluginCall, Value = "Foo.SetMode", Extra = "me\nFast", Option = "Foo.GetMode" });
        Assert.True(Share.TryRead(Share.One(flow), out var copies, out _));
        Assert.Equal("me\nFast", copies[0].Cards[0].Extra);
        Assert.Equal("Foo.GetMode", copies[0].Cards[0].Option);
    }
}
