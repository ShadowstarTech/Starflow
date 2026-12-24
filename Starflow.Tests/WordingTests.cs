using System.IO;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public sealed class WordingTests
{
    [Theory]
    [InlineData(0, "0 sec")]
    [InlineData(0.4, "0.4 sec")]
    [InlineData(0.25, "0.25 sec")]
    [InlineData(5, "5 sec")]
    [InlineData(1.25, "1.25 sec")]
    [InlineData(0.125, "0.125 sec")]
    [InlineData(59.9999, "1 min")]
    [InlineData(61.25, "1 min 1.25 sec")]
    [InlineData(90, "1 min 30 sec")]
    [InlineData(900, "15 min")]
    [InlineData(3600, "1 hr")]
    [InlineData(3905, "1 hr 5 min 5 sec")]
    [InlineData(-3, "0 sec")]
    public void TimesReadAsSecondsAndMinutes(double seconds, string said) => Assert.Equal(said, Timing.Say(seconds));

    [Fact]
    public void WaitCardsSaySeconds()
    {
        var card = Catalog.Make(Section.Do, CardType.Wait);
        Assert.Equal("Wait 0.5 sec", card.Label);
        card.WaitMs = 5000;
        Assert.Equal("Wait 5 sec", card.Label);
        card.WaitMs = 1250;
        Assert.Equal("Wait 1.25 sec", card.Label);
    }

    [Fact]
    public void AddListLinesStayShort()
    {
        foreach (var card in Catalog.For(Section.When).Concat(Catalog.For(Section.Do)))
            Assert.True(card.Hint.Length <= 42, $"{card.Label}: {card.Hint} ({card.Hint.Length})");
    }

    [Theory]
    [InlineData(Section.Do, "dismiss", CardType.Minion)]
    [InlineData(Section.Do, "delay", CardType.Wait)]
    [InlineData(Section.When, "dm", CardType.Tell)]
    [InlineData(Section.When, "server", CardType.Arrived)]
    [InlineData(Section.When, "bard", CardType.NearPlayer)]
    public void SearchFindsWordsThatAreNotShown(Section section, string text, string type) =>
        Assert.Contains(Catalog.Search(section, text), c => c.Type == type);

    // Revert looks a card up by its slot. One without a slot says it is put back and then is not.
    [Fact]
    public void EveryCardThatIsPutBackHasASlot()
    {
        foreach (var info in Catalog.For(Section.Do))
        {
            var card = Catalog.Make(Section.Do, info.Type);
            card.Value = "Mogmail";
            card.Extra = "x";
            if (card.Option.Length == 0) card.Option = "x";
            if (CardType.IsSlotted(card)) Assert.True(Engine.SlotKey(card) is not null, info.Label);
        }
        Assert.Equal("plugin:mogmail", Engine.SlotKey(new Card { Type = CardType.PluginSet, Value = " Mogmail " }));
        Assert.True(CardType.IsSlotted(new Card { Type = CardType.Collection, Value = "Chat" }));
    }

    [Fact]
    public void CollectionsReadFromSavedSettings()
    {
        var folder = Directory.CreateTempSubdirectory("starflow").FullName;
        try
        {
            Assert.Null(PluginCollections.IsOn(folder, "Chat"));
            File.WriteAllText(Path.Combine(folder, "dalamudConfig.json"),
                """{ "SavedProfiles": { "$type": "x", "$values": [ { "n": "Chat", "e": true }, { "n": "Combat", "e": false }, { "n": "Odd" } ] } }""");
            Assert.True(PluginCollections.IsOn(folder, "Chat"));
            Assert.False(PluginCollections.IsOn(folder, "Combat"));
            Assert.Null(PluginCollections.IsOn(folder, "chat"));
            Assert.Null(PluginCollections.IsOn(folder, "Odd"));
            File.WriteAllText(Path.Combine(folder, "dalamudConfig.json"), "{ half");
            Assert.Null(PluginCollections.IsOn(folder, "Chat"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
