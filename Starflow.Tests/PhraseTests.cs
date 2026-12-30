using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class PhraseTests
{
    // These come out ready. The rest need the player's own pick, such as which design.
    private static readonly HashSet<string> NeedsAPick = [CardType.PluginControl, CardType.Glamour, CardType.GearSet, CardType.Moodle, CardType.PluginSet, CardType.Collection];

    [Fact]
    public void EveryPhraseMakesAWorkingCard()
    {
        foreach (var phrase in Phrases.All)
        {
            var info = CardTable.Find(phrase.Type);
            Assert.True(info is not null, phrase.Say);
            Assert.True(phrase.When == CardType.IsCondition(phrase.Type), phrase.Say);
            var card = phrase.Make(phrase.When ? Section.When : Section.Do);
            var gap = Catalog.Missing(card);
            Assert.True(NeedsAPick.Contains(phrase.Type) || gap is null, $"{phrase.Say}: {gap}");
            if (phrase.Type == CardType.State) Assert.True(StateTable.All.Any(s => s.Key == phrase.Value), phrase.Say);
        }
        Assert.Equal(Phrases.All.Count, Phrases.All.Select(p => (p.When, p.Say)).Distinct().Count());
        Assert.All(Phrases.Common, type => Assert.NotNull(CardTable.Find(type)));
    }

    [Theory]
    [InlineData(true, "when I log in", "I log in")]
    [InlineData(true, "raining", "it rains")]
    [InlineData(true, "someone waves at me", "someone uses an emote on me")]
    [InlineData(true, "dm", "someone sends me a tell")]
    [InlineData(true, "queue pops", "my duty is ready")]
    [InlineData(false, "turn the music down", "turn the music down")]
    [InlineData(false, "mute music", "turn the music off")]
    [InlineData(false, "go home", "take me home")]
    [InlineData(false, "popup", "show a pop-up")]
    public void PlainWordsFindTheCard(bool when, string typed, string said) =>
        Assert.Equal(said, Phrases.Search(when, typed).FirstOrDefault()?.Say);

    [Fact]
    public void OnlyFillerFindsNothing()
    {
        Assert.Empty(Phrases.Search(true, "when I am in the"));
        Assert.Empty(Phrases.Search(true, "zzz"));
    }

    [Fact]
    public void AnExampleReplacesTheSettingsAndLeavesTheRest()
    {
        var card = new Card { Section = Section.When, Type = CardType.State, Value = "Mounted", Not = true, Note = "Mine", All = true, More = ["Fishing"] };
        var id = card.Id;
        Phrases.All.First(p => p.Say == "I'm crafting").Fill(card);
        Assert.Equal(("Crafting", false, "Mine", id, 0), (card.Value, card.Not, card.Note, card.Id, card.More.Count));
    }

    [Fact]
    public void ThreeAnswersMakeAFlow()
    {
        var when = Phrases.All.First(p => p.Say == "I'm fishing");
        var down = Phrases.All.First(p => p.Say == "turn the music down");
        var flow = Phrases.Build(when, [down], true);
        Assert.Equal("Turn the Music Down When I'm Fishing", flow.Name);
        Assert.False(flow.Enabled);
        Assert.Equal(StopMode.Revert, flow.OnStop);
        Assert.Empty(Catalog.Missing(flow));
        Assert.Equal([Section.When, Section.Do], flow.Cards.Select(c => c.Section));
        Assert.Equal(StopMode.Keep, Phrases.Build(when, [down], false, " Mine ").OnStop);
        Assert.Equal("Mine", Phrases.Build(when, [down], false, " Mine ").Name);
    }

    [Fact]
    public void ForYourPluginsLeavesOutWhatYouHave()
    {
        List<SharedIndex.Entry> list = [new() { File = "a", Needs = ["Moodles"] }, new() { File = "b", Needs = ["Glamourer"] }, new() { File = "c" }, new() { File = "d", Needs = ["Moodles"] }];
        Assert.Equal(["a"], SharedIndex.ForPlugins(list, n => n == "Moodles", [new FlowItem { SharedFrom = "d" }]).Select(e => e.File));
    }
}
