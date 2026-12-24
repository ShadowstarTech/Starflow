using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public sealed class SavedListTests
{
    private readonly List<SavedList> lists = [];

    private static Card Zones(string value) => new() { Section = Section.When, Type = CardType.Zone, Value = value };

    private static Card Toast(params string[] texts)
    {
        var card = new Card { Section = Section.Do, Type = CardType.Toast };
        RandomPick.Put(card, texts);
        return card;
    }

    private static FlowItem Flow(params Card[] cards) => new() { Name = "Test", Notes = "about", Cards = [.. cards] };

    [Fact]
    public void AChangeOnOneCardReachesTheListAndTheOtherCards()
    {
        var (one, two, own) = (Zones("=129|=130"), Zones("=5"), Zones("=5"));
        List<FlowItem> flows = [Flow(one), Flow(two, own)];
        var list = SavedLists.Save(lists, one, " Cozy Zones ");
        Assert.Equal("Cozy Zones", list.Name);
        SavedLists.Use(two, list);
        Assert.Equal("=129|=130", two.Value);

        SavedLists.Put(two, ["=129"]);
        SavedLists.Changed(lists, flows, two);
        Assert.Equal(["=129"], list.Values);
        Assert.Equal("=129", one.Value);
        Assert.Equal("=5", own.Value);
        Assert.Equal(2, SavedLists.Uses(flows, list.Id));
    }

    [Fact]
    public void ADeletedListLeavesItsCardsAsTheyAre()
    {
        var card = Zones("Mist|The Goblet");
        List<FlowItem> flows = [Flow(card)];
        SavedLists.Delete(lists, flows, SavedLists.Save(lists, card, "Homes").Id);
        Assert.Empty(lists);
        Assert.Equal(("Mist|The Goblet", ""), (card.Value, card.ListId));
    }

    [Fact]
    public void AListOnlyFitsItsOwnKindOfCard()
    {
        var weather = new Card { Section = Section.When, Type = CardType.Weather, ListId = SavedLists.Save(lists, Zones("Mist"), "Homes").Id };
        Assert.Null(SavedLists.Find(lists, weather));
        Assert.True(SavedLists.Tidy(lists, [Flow(weather)]));
        Assert.Equal("", weather.ListId);
        // Words are the same everywhere they are shown.
        var banner = new Card { Section = Section.Do, Type = CardType.Banner, ListId = SavedLists.Save(lists, Toast("Hi", "Hello"), "Greetings").Id };
        Assert.True(SavedLists.Tidy(lists, [Flow(banner)]));
        Assert.Equal(["Hi", "Hello"], RandomPick.Pool(banner));
        Assert.False(SavedLists.Tidy(lists, [Flow(banner)]));
        Assert.Equal("Homes 2", SavedLists.Free(lists, CardType.Zone, "homes".Replace('h', 'H')));
    }

    [Fact]
    public void AFlowFromABackupKeepsItsOwnValues()
    {
        var card = Zones("Mist");
        var list = SavedLists.Save(lists, card, "Homes");
        var same = Zones("Mist");
        var older = Zones("Shirogane");
        var stranger = Zones("Mist");
        (same.ListId, older.ListId, stranger.ListId) = (list.Id, list.Id, "someone else's");
        SavedLists.Arrive(lists, [Flow(same, older, stranger)]);
        Assert.Equal([list.Id, "", ""], new[] { same, older, stranger }.Select(c => c.ListId));
        Assert.Equal("Shirogane", older.Value);
    }

    [Fact]
    public void RandomValuesStayWholeAndKeepTheFirstOnTheCard()
    {
        var card = Toast("A | B", " A | B ", "", "C, D");
        Assert.Equal("A | B", card.Value);
        Assert.Equal(["C, D"], card.More);
        Assert.Equal("Toast \"A | B\", or 1 more", Catalog.Label(card));
        Assert.Contains("C, D", Catalog.Spelled(card));

        var sound = new Card { Section = Section.Do, Type = CardType.Sound, Number = 3 };
        RandomPick.Put(sound, ["3", "7"]);
        Assert.Equal(3, sound.Number);
        Assert.Equal([3, 7], RandomPick.Each(sound).Select(c => c.Number));
        Assert.Null(Catalog.Missing(sound));
        sound.More.Add("40");
        Assert.NotNull(Catalog.Missing(sound));
        // Changing what kind of sound it is drops the others.
        Sounds.Change(sound, Sounds.File);
        Assert.Empty(sound.More);
    }

    [Fact]
    public void ACopyDoesNotShareItsValues()
    {
        var card = Toast("One", "Two");
        card.Copy().More.Add("Three");
        Assert.Equal(["Two"], card.More);
    }

    [Fact]
    public void ACombatCommandAnywhereInTheListHoldsAReactiveFlow()
    {
        var command = new Card { Section = Section.Do, Type = CardType.Command };
        RandomPick.Put(command, ["/wave", "/ac \"Holy\""]);
        var flow = Flow(new Card { Section = Section.When, Type = CardType.Vitals, Option = "me-hp", Value = "<50%" }, command);
        Assert.Contains(Catalog.Missing(flow), m => m.Contains("action or macro"));
    }

    [Fact]
    public void ShareCodesCarryTheValuesButNotTheListOrFilePaths()
    {
        var zones = Zones("Mist|The Goblet");
        SavedLists.Save(lists, zones, "Homes");
        var files = new Card { Section = Section.Do, Type = CardType.Sound, Option = Sounds.File, Number = 60 };
        RandomPick.Put(files, [@"C:\Users\Me\a.wav", @"C:\Users\Me\b.wav"]);
        Assert.True(Share.TryRead(Share.Code([Flow(zones, Toast("One", "Two"), files)], out var blanked), out var flows, out _));
        Assert.Equal(1, blanked);
        var cards = flows[0].Cards;
        Assert.Equal(("Mist|The Goblet", ""), (cards[0].Value, cards[0].ListId));
        Assert.Equal(["One", "Two"], RandomPick.Pool(cards[1]));
        Assert.Equal("", cards[2].Value);
        Assert.Empty(cards[2].More);
        // Hidden values on a card that can't use them don't travel.
        var odd = Zones("Mist");
        odd.More = ["secret"];
        Assert.True(Share.TryRead(Share.Code([Flow(odd)], out _), out flows, out _));
        Assert.Empty(flows[0].Cards[0].More);
    }

    [Fact]
    public void PublishChecksEveryValue()
    {
        PublishForm.Draft Make(Card card, bool tick, params string[] people) =>
            PublishForm.Make(Flow(card), "Greetings", "about", people, tick ? [card.Id] : [])!;

        // Text is left out until it is ticked, and then all of it goes.
        var hello = Toast("Hello there", "Good evening");
        Assert.Empty(Make(hello, false).Flow.Cards[0].More);
        Assert.Equal("Hello there\nGood evening", Make(hello, false).Typed[0].Text);
        Assert.Equal(["Hello there", "Good evening"], RandomPick.Pool(Make(hello, true).Flow.Cards[0]));

        // A name in the last one keeps the whole card back, ticked or not.
        var named = Make(Toast("Hello there", "Hello Ann Ash"), true, "Ann Ash@Gilgamesh");
        Assert.NotEqual("", named.Typed[0].Why);
        Assert.Equal(("", 0), (named.Flow.Cards[0].Value, named.Flow.Cards[0].More.Count));

        // A command that would be fine alone doesn't cover for one that isn't.
        var command = new Card { Section = Section.Do, Type = CardType.Command };
        RandomPick.Put(command, ["/wave", "/tell Ann Ash@Gilgamesh hi"]);
        Assert.Empty(Make(command, false).Flow.Cards[0].More);

        // A token in front doesn't cover for the Moodle behind it.
        var moodle = new Card { Section = Section.Do, Type = CardType.Moodle, Option = Moodles.PutOn };
        RandomPick.Put(moodle, ["{v:battery}", "Private/Thing"]);
        var left = Make(moodle, true);
        Assert.Contains(left.LeftOut, l => l.Contains("Moodle"));
        Assert.Empty(RandomPick.Pool(left.Flow.Cards[0]));
    }

    [Fact]
    public void UndoBringsTheListBackWithItsCards()
    {
        var history = new UndoHistory();
        var (one, two) = (Zones("Mist"), Zones("Mist"));
        List<FlowItem> flows = [Flow(one), Flow(two)];
        history.Note(flows, [], lists);
        var list = SavedLists.Save(lists, one, "Homes");
        SavedLists.Use(two, list);
        history.Note(flows, [], lists);
        Assert.Equal("save the list Homes", history.NextUndo?.What);

        SavedLists.Put(one, ["Mist", "Shirogane"]);
        SavedLists.Changed(lists, flows, one);
        history.Note(flows, [], lists);
        Assert.Equal("change the list Homes", history.NextUndo?.What);

        history.Undo(flows, [], _ => { }, _ => { }, lists);
        Assert.Equal(["Mist"], lists[0].Values);
        Assert.All(flows, f => Assert.Equal("Mist", f.Cards[0].Value));
        Assert.False(SavedLists.Tidy(lists, flows));
        history.Undo(flows, [], _ => { }, _ => { }, lists);
        Assert.Empty(lists);
        Assert.All(flows, f => Assert.Equal("", f.Cards[0].ListId));
    }
}
