using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public class SharedFlowsTests
{
    [Fact]
    public void ParseDropsUnsafeFileNames()
    {
        const string json = """
        [ { "File": "b.json", "Name": "Bee" }, { "File": "a.json" }, { "File": "../x.json" }, { "File": "sub/y.json" }, { "Name": "no file" } ]
        """;
        var list = SharedIndex.Parse(json);
        Assert.Equal(["a.json", "Bee"], list.Select(e => e.Name));
        Assert.EndsWith("/flows/b.json", list[1].Url);
    }

    [Fact]
    public void SearchAndHeadings()
    {
        const string json = """
        [ { "File": "a.txt", "Name": "Busy in Duties", "Group": "status" }, { "File": "b.txt", "Name": "Keeper", "Needs": ["Moodles"], "Group": "Something New" }, { "File": "c.txt", "Name": "Wave", "Description": "Waves back" } ]
        """;
        var list = SharedIndex.Parse(json);
        Assert.Equal(["Status", "More", "More"], list.Select(e => e.Group));
        Assert.Equal(["Keeper"], SharedIndex.Search(list, "moodles").Select(e => e.Name));
        Assert.Equal(["Wave"], SharedIndex.Search(list, "back wave").Select(e => e.Name));
        Assert.Equal(3, SharedIndex.Search(list, "  ").Count);
        Assert.Empty(SharedIndex.Search(list, "duties moodles"));
    }

    private static FlowItem Shared(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "flows"))) dir = dir.Parent;
        Assert.True(Share.TryRead(File.ReadAllText(Path.Combine(dir!.FullName, "flows", file + ".txt")), out var flows, out _));
        return flows[0];
    }

    private static World Now(string states = "", string places = "", string status = "", string duty = "", string weather = "",
        string role = "", int level = 0, int party = 0, int nearby = 0, bool alliance = false, int missed = 0, Moment? moment = null, ChatLine? chat = null) => new()
    {
        LoggedIn = true, States = Set(states), Places = Set(places), OnlineStatus = status, DutyName = duty, Weather = weather, Role = role, Level = level,
        PartySize = party, Nearby = nearby, Alliance = alliance, MissedTells = missed, Happened = moment is null ? [] : [moment], Chat = chat is null ? [] : [chat],
    };

    private static System.Collections.Generic.HashSet<string> Set(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

    // A few of the shared flows, held against a moment they are for and one they are not.
    [Fact]
    public void SharedFlowsStartWhenTheySay()
    {
        void Check(string file, World yes, World no)
        {
            var flow = Shared(file);
            Assert.True(Eval.SectionMatches(flow, Section.When, yes), file + " should start");
            Assert.False(Eval.SectionMatches(flow, Section.When, no), file + " should not start");
        }
        Check("busy-in-high-end-duties", Now("InDuty", duty: "AAC Heavyweight M4 (Savage)"), Now("InDuty", duty: "The Aurum Vale"));
        Check("looking-for-party-in-town", Now(places: "Town", role: "Healer"), Now("InParty", "Town", role: "Healer"));
        Check("looking-to-meld-in-town", Now(places: "Town", role: "Crafter", level: 100), Now(places: "Town", role: "Crafter", level: 60));
        Check("missed-tells", Now(missed: 2, status: "Online"), Now(missed: 2, status: "Away from Keyboard"));
        Check("missed-tells", Now(missed: 1), Now("Background", missed: 1));
        Check("still-busy-reminder", Now(status: "Busy"), Now("InDuty", status: "Busy"));
        Check("save-power-while-away", Now(status: "Away from Keyboard"), Now(status: "Online"));
        Check("fewer-effects-in-big-groups", Now("InDuty", party: 8), Now("InDuty", party: 4));
        Check("fewer-effects-in-crowds", Now(nearby: 45), Now(nearby: 12));
        Check("rainy-day-outfit", Now(weather: "Showers"), Now(weather: "Clear Skies"));
        Check("softer-music-at-home", Now(places: "Housing Indoor"), Now(places: "Inn Indoor"));
        Check("role-playing-at-venues", Now(places: "Housing"), Now(places: "Town"));
        Check("duty-pop-alarm", Now(moment: new Moment(Moments.Duty, "pop", "The Aurum Vale", 1)), Now(moment: new Moment(Moments.Duty, "completed", "The Aurum Vale", 1)));
        Check("home-after-duty", Now(moment: new Moment(Moments.Duty, "completed", "The Aurum Vale", 90)), Now("InDuty", moment: new Moment(Moments.Duty, "completed", "The Aurum Vale", 5)));
        Check("decline-party-invites-while-role-playing", Now(status: "Role-playing", moment: new Moment(Moments.Invited, "party", "Ada Moon", 1)), Now(status: "Online", moment: new Moment(Moments.Invited, "party", "Ada Moon", 1)));
        Check("ready-check-alarm", Now(moment: new Moment(Moments.Invited, "ready", "", 1)), Now(moment: new Moment(Moments.Invited, "party", "", 1)));
        Check("hunt-called", Now(chat: new ChatLine("shout", "Someone", "S rank up in Kozama'uka", 1, false)), Now(chat: new ChatLine("shout", "Someone", "ranks of players needed", 1, false)));
        Check("hunt-called", Now(chat: new ChatLine("ls", "Someone", "Hunt train in 10", 1, false)), Now(chat: new ChatLine("say", "Someone", "Hunt train in 10", 1, false)));
    }

    // tools/flows.py keeps its own copy of the headings and of which cards need a plugin.
    [Fact]
    public void TheToolKnowsTheSameHeadingsAndPlugins()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tools", "flows.py"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var tool = File.ReadAllText(Path.Combine(dir!.FullName, "tools", "flows.py"));
        Assert.Contains("GROUPS = (" + string.Join(", ", SharedIndex.Groups.Select(g => $"\"{g}\"")) + ")", tool);
        foreach (var info in CardTable.All)
        {
            // Cards whose plugin depends on what is filled in are worked out in the tool, not listed.
            if (Catalog.PluginsOf(new Card { Type = info.Type }).FirstOrDefault() is { } plugin && !info.Type.StartsWith("plugin-", StringComparison.Ordinal))
                Assert.Contains($"\"{info.Type}\": \"{plugin}\"", tool);
        }
    }

    // Every file the index lists is in the folder and reads as flows. Runs in CI on each push.
    [Fact]
    public void RepoIndexMatchesFiles()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "flows"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var folder = Path.Combine(dir!.FullName, "flows");
        var entries = SharedIndex.Parse(File.ReadAllText(Path.Combine(folder, "index.json")));
        Assert.NotEmpty(entries);
        // Get Started has something under each topic, and no listing names one it doesn't know.
        Assert.All(SharedIndex.Topics, t => Assert.InRange(SharedIndex.InTopic(entries, t.Name).Count, 2, 6));
        Assert.All(entries.Where(e => e.Topic.Length > 0), e => Assert.Contains(e.Topic, SharedIndex.Topics.Select(t => t.Name)));
        // Nothing else in there: the list, the readme, and one code file for each flow.
        Assert.Equal(entries.Select(e => e.File).Append("README.md").Append("index.json").Order(StringComparer.Ordinal),
            Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
        foreach (var entry in entries)
        {
            var path = Path.Combine(folder, entry.File);
            Assert.True(File.Exists(path), entry.File);
            Assert.True(Share.TryRead(File.ReadAllText(path), out var flows, out var error), entry.File + ": " + error);
            Assert.All(flows, f => Assert.All(f.Cards, c => Assert.NotNull(CardTable.Find(c.Type))));
            Assert.All(flows, f => Assert.False(f.Enabled));
            FlowSwitch.FlowById = id => flows.Find(f => f.Id == id);
            try { Assert.All(flows, f => Assert.Empty(Catalog.Missing(f))); }
            finally { FlowSwitch.FlowById = _ => null; }
            Assert.StartsWith(Share.CodePrefix, File.ReadAllText(path));
            Assert.Empty(PublishForm.Private(flows));
            Assert.Equal(SharedIndex.Mark(File.ReadAllText(path)), entry.Mark);
            Assert.Equal(flows.Count, entry.Flows);
            foreach (var name in flows.SelectMany(f => f.Cards).SelectMany(Catalog.PluginsOf))
                Assert.True(entry.Needs.Contains(name, StringComparer.OrdinalIgnoreCase), $"{entry.File}: index.json should list {name} under Needs");
        }
    }
}

public class CardOffTests
{
    private static Card C(Section s, string type, string value, bool off = false) => new() { Section = s, Type = type, Value = value, Off = off };

    [Fact]
    public void OffCardsAreSkipped()
    {
        var world = new World { LoggedIn = true, Places = new(StringComparer.OrdinalIgnoreCase) { "Inn" } };
        var flow = new FlowItem { Cards = [C(Section.When, CardType.Place, "Inn"), C(Section.When, CardType.Place, "Town", off: true)] };
        Assert.True(Eval.SectionMatches(flow, Section.When, world));
        Assert.Single(flow.Active(Section.When));
        Assert.Equal(2, flow.In(Section.When).Count);

        flow.Cards[0].Off = true;
        Assert.False(Eval.SectionMatches(flow, Section.When, world));
        Assert.Contains(Eval.Explain(flow, world), l => l.Contains("only cards that are off"));
    }

    [Fact]
    public void OffCardsDoNotBlockOrFlagReactive()
    {
        var flow = new FlowItem
        {
            Cards = [C(Section.When, CardType.Place, "Inn"), C(Section.When, CardType.Chat, "hi", off: true), C(Section.Do, CardType.Command, "", off: true)],
        };
        Assert.Empty(Catalog.Missing(flow));
        Assert.False(Catalog.IsReactive(flow));
        Assert.True(Share.TryRead(Share.One(flow), out var back, out _));
        Assert.True(back[0].Cards[1].Off);
    }
}

public class CardNoteTests
{
    [Fact]
    public void NoteReplacesTitleAndRoundTrips()
    {
        var card = new Card { Section = Section.When, Type = CardType.Place, Value = "Inn" };
        Assert.Equal(card.Label, card.Title);
        Assert.Equal(card.Label, card.Described);
        card.Note = "  Resting  ";
        Assert.Equal("Resting", card.Title);
        Assert.Equal(card.Label + " (Resting)", card.Described);
        var flow = new FlowItem { Cards = [card] };
        Assert.Contains(Eval.Explain(flow, new World { LoggedIn = true }), l => l.Contains("(Resting)"));
        Assert.True(Share.TryRead(Share.One(flow), out var back, out _));
        Assert.Equal("  Resting  ", back[0].Cards[0].Note);
    }
}

public class ShareCodeTests
{
    [Fact]
    public void CodeRoundTripsAndBlanksWebhooks()
    {
        var flow = new FlowItem
        {
            Name = "Code test",
            Cards =
            [
                new Card { Section = Section.When, Type = CardType.Place, Value = "Inn", Note = "Resting", Off = true },
                new Card { Section = Section.Do, Type = CardType.Collection, Value = "Combat", Flag = false },
                new Card { Section = Section.Do, Type = CardType.Webhook, Value = "https://discord.com/api/webhooks/1/secret" },
            ],
        };
        var code = Share.Code([flow], out var blanked);
        Assert.StartsWith(Share.CodePrefix, code);
        Assert.DoesNotContain('\n', code);
        Assert.Equal(1, blanked);
        Assert.Equal("https://discord.com/api/webhooks/1/secret", flow.Cards[2].Value);

        Assert.True(Share.TryRead(code, out var back, out var error), error);
        var cards = Assert.Single(back).Cards;
        Assert.Equal(("Resting", true), (cards[0].Note, cards[0].Off));
        Assert.False(cards[1].Flag);
        Assert.Equal(string.Empty, cards[2].Value);
        Assert.True(code.Length < Share.One(flow).Length);
    }

    [Fact]
    public void SeveralFlowsAndDamagedCodes()
    {
        var code = Share.Code([new FlowItem { Name = "A" }, new FlowItem { Name = "B" }], out _);
        Assert.True(Share.TryRead("  " + code.ToLowerInvariant()[..4].ToUpperInvariant() + code[4..] + "  ", out var back, out _));
        Assert.Equal(["A", "B"], back.Select(f => f.Name));
        for (var cut = Share.CodePrefix.Length + 1; cut < code.Length - 16; cut++)
        {
            Assert.False(Share.TryRead(code[..cut], out _, out var error), $"cut at {cut}");
            Assert.Contains("cut short", error);
        }
    }

    [Fact]
    public void SoundCardNeedsANumber()
    {
        var card = Catalog.Make(Section.Do, CardType.Sound);
        Assert.Null(Catalog.Missing(card));
        Assert.Equal("Sound <se.1>", card.Label);
        card.Number = 0;
        Assert.NotNull(Catalog.Missing(card));
    }
}
