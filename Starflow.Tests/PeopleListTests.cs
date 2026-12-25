using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// The pick list on the cards that ask who, which duty, or which role.
public sealed class PeopleListTests
{
    private static Card When(string type, string value = "", string extra = "", string option = "", string detail = "") =>
        new() { Section = Section.When, Type = type, Value = value, Extra = extra, Option = option, Detail = detail, Number = 10 };

    private static World Tell(string from) => new() { Chat = [new ChatLine("tell", from, "hi", 1, false)] };

    private static FlowItem Flow(params Card[] cards) => new() { Name = "Test", Cards = [.. cards] };

    [Fact]
    public void A_picked_name_is_the_whole_name()
    {
        Assert.True(Match.AnyName(["Ann Ash"], "=Ann Ash"));
        Assert.False(Match.AnyName(["Ann Ashford"], "=Ann Ash"));
        Assert.True(Match.AnyName(["Ann Ashford"], "Ann Ash"));
        Assert.True(Match.AnyName(["Bo Cat", "Bo Cat@Gilgamesh"], "=Ann Ash|=Bo Cat"));
        Assert.False(Match.AnyName(["Ann Ash"], "="));
        Assert.True(Eval.Sender("Ann Ash@Gilgamesh", "=Ann Ash"));
        Assert.True(Eval.Sender("Ann Ash", "Bo Cat|Ann Ash"));
        Assert.False(Eval.Sender("Ann Ashford", "=Ann Ash"));
        Assert.False(Eval.Sender("Ann Ash", "="));
    }

    [Fact]
    public void A_target_can_be_one_of_several_names()
    {
        var box = new World { Target = "npc", TargetName = "Moogle Letter Box" };
        Assert.True(Eval.CardMatches(When(CardType.Target, "any", "Letter Box"), box));
        Assert.True(Eval.CardMatches(When(CardType.Target, "any", "=Ann Ash|=Moogle Letter Box"), box));
        Assert.False(Eval.CardMatches(When(CardType.Target, "any", "=Letter Box"), box));
        Assert.Equal("Target Moogle Letter Box", When(CardType.Target, "any", "=Moogle Letter Box").Label);
        Assert.Equal("Target player", When(CardType.Target, "player").Label);
    }

    [Fact]
    public void Typed_names_join_the_list()
    {
        ListItem[] here = [new("Ann Ash", "Ann Ash"), new("Bo Cat", "Bo Cat")];
        // One that is around counts as picked. Another is kept as typed.
        Assert.Equal(["=Ann Ash", "Cy"], ValueList.Own([], "ann ash, Cy", here, true, false));
        // Where only whole names count, every one is a whole name, and one typed before stays single.
        Assert.Equal(["Ann Ash", "=Cy Dee"], ValueList.Own(["Ann Ash"], "Ann Ash\nCy Dee", here, true, true));
        Assert.Equal(["Ann Ash@Gilgamesh"], ValueList.Own([], "Ann Ash@Gilgamesh", [], false, true));
        Assert.Empty(ValueList.Own([], " , ", here, true, false));
    }

    [Fact]
    public void Duties_by_kind_and_by_name()
    {
        var before = Eval.DutyName;
        Eval.DutyName = id => id switch { 5 => "the Aurum Vale", 6 => "the Aurum Vale", 7 => "Halatali", _ => string.Empty };
        try
        {
            var vale = new World { States = ["InDuty"], Places = ["Dungeon"], DutyName = "the Aurum Vale", DutyId = 6, TerritoryName = "The Aurum Vale" };
            bool On(string value) => Eval.CardMatches(When(CardType.Duty, value), vale);
            Assert.True(On("in"));
            Assert.False(On("out"));
            Assert.True(On("trial|dungeon"));
            Assert.False(On("trial|raid"));
            Assert.True(On("=6"));
            // The other copy of the same duty.
            Assert.True(On("=7|=5"));
            Assert.False(On("=7"));
            Assert.True(On("aurum"));
            Assert.True(On("/^the aurum/"));
            Assert.False(Eval.CardMatches(When(CardType.Duty, "=6"), new World { DutyId = 0, DutyName = "" }));

            Assert.Equal("In a Duty", When(CardType.Duty, "in").Label);
            Assert.Equal("Duty Any Dungeon", When(CardType.Duty, "dungeon").Label);
            Assert.Equal("Duty: The Aurum Vale, Halatali", When(CardType.Duty, "=5|=7").Label);

            var pop = new World { Happened = [new Moment(Moments.Duty, "pop", "Halatali", 1)] };
            Assert.True(Eval.CardMatches(When(CardType.DutyMoment, "=7", option: "pop"), pop));
            Assert.False(Eval.CardMatches(When(CardType.DutyMoment, "=5", option: "pop"), pop));
        }
        finally { Eval.DutyName = before; }
    }

    [Fact]
    public void The_cards_own_duty_words_are_kept_as_words()
    {
        var dungeon = Catalog.DutyKinds.First(k => k.Key == "dungeon");
        Assert.Equal(["dungeon"], ValueList.Add(["in"], [dungeon], true, Catalog.DutyKinds));
        foreach (var kind in Catalog.DutyKinds) Assert.Equal(kind.Key, ValueList.Token(kind, true));
    }

    [Theory]
    [InlineData("DPS", 2, 1, "Melee DPS")]
    [InlineData("DPS", 2, 2, "Melee DPS")]
    [InlineData("DPS", 3, 2, "Physical Ranged DPS")]
    [InlineData("DPS", 3, 4, "Magical Ranged DPS")]
    [InlineData("Healer", 4, 5, "")]
    public void Dps_comes_in_three_kinds(string role, int kind, int stat, string want)
    {
        Assert.Equal(want, Catalog.RoleType(role, kind, stat));
        var me = new World { Role = role, RoleType = want };
        Assert.True(Eval.CardMatches(When(CardType.Role, role), me));
        Assert.Equal(want == "Melee DPS", Eval.CardMatches(When(CardType.Role, "Tank|Melee DPS"), me));
    }

    [Fact]
    public void Cards_that_ask_who_share_their_lists()
    {
        var tell = When(CardType.Tell, extra: "=Ann Ash");
        var near = When(CardType.NearPlayer, ">=1", option: "at-name|anyone");
        var name = When(CardType.NearbyName);
        var join = new Card { Section = Section.Do, Type = CardType.Answer, Option = Answers.Join };
        List<SavedList> lists = [];
        FlowItem[] flows = [Flow(tell, near), Flow(name, join)];

        var list = SavedLists.Save(lists, tell, "Regulars", ListField.Extra);
        Assert.Equal(SavedLists.Players, list.Kind);
        SavedLists.Use(near, list, ListField.Extra);
        SavedLists.Use(near, list, ListField.Detail);
        SavedLists.Use(name, list);
        SavedLists.Use(join, list, ListField.Extra);
        Assert.Equal(4, SavedLists.Uses(flows, list.Id));

        SavedLists.Put(tell, ["=Ann Ash", "=Bo Cat"], ListField.Extra);
        SavedLists.Changed(lists, flows, tell, ListField.Extra);
        Assert.All([near.Extra, near.Detail, name.Value, join.Extra], v => Assert.Equal("=Ann Ash|=Bo Cat", v));
        Assert.Equal(">=1", near.Value);
        Assert.False(SavedLists.Tidy(lists, flows));

        // The card now asks for an effect, so a list of names no longer fits that field.
        near.Option = "effect|anyone";
        Assert.True(SavedLists.Tidy(lists, flows));
        Assert.Null(near.DetailListId);
        Assert.Equal(list.Id, near.ExtraListId);
    }

    [Fact]
    public void An_emptied_list_never_means_anyone()
    {
        var tell = When(CardType.Tell, extra: "=Ann Ash");
        var join = new Card { Section = Section.Do, Type = CardType.Answer, Option = Answers.Join };
        List<SavedList> lists = [];
        FlowItem[] flows = [Flow(tell), Flow(join)];
        SavedLists.Use(join, SavedLists.Save(lists, tell, "Regulars", ListField.Extra), ListField.Extra);
        Assert.True(Eval.CardMatches(tell, Tell("Ann Ash")));

        SavedLists.Put(tell, [], ListField.Extra);
        SavedLists.Changed(lists, flows, tell, ListField.Extra);
        Assert.Empty(lists[0].Values);
        foreach (var card in new[] { tell, join })
        {
            Assert.False(string.IsNullOrWhiteSpace(card.Extra));
            Assert.True(SavedLists.FitsNothing(card, ListField.Extra));
            Assert.Empty(SavedLists.Get(card, ListField.Extra));
        }
        Assert.False(Eval.CardMatches(tell, Tell("Ann Ash")));
        Assert.False(Eval.Sender("Ann Ash", join.Extra));
        // An invite or a target with no name isn't on the list either.
        Assert.False(Eval.Sender(string.Empty, join.Extra));
        Assert.False(Match.AnyOf(string.Empty, join.Extra));
        Assert.False(SavedLists.Tidy(lists, flows));

        // Still nobody once the list is gone, until someone is picked.
        SavedLists.Delete(lists, flows, lists[0].Id);
        Assert.False(Eval.Sender("Ann Ash", join.Extra));
        Assert.Equal("Tell from Nobody", tell.Label);
        SavedLists.Put(tell, ["=Ann Ash"], ListField.Extra);
        Assert.True(Eval.CardMatches(tell, Tell("Ann Ash")));

        // Without a saved list, blank is still anyone.
        SavedLists.Put(tell, [], ListField.Extra);
        Assert.True(Eval.CardMatches(tell, Tell("Ann Ash")));
    }

    [Fact]
    public void Names_stay_here_when_a_flow_is_published()
    {
        var tell = When(CardType.Tell, extra: "=Ann Ash|=Bo Cat");
        tell.ExtraListId = "zz-list";
        var near = When(CardType.NearPlayer, ">=1", "=Ann Ash", "at-name|anyone", "=Bo Cat");
        near.DetailListId = "zz-list";
        var duty = When(CardType.Duty, "=5|dungeon");
        var flow = Flow(tell, near, duty, When(CardType.Character, "Ann Ash@Gilgamesh"), new Card { Section = Section.Do, Type = CardType.Answer, Option = Answers.Join, Extra = "=Ann Ash" });
        var draft = PublishForm.Make(flow, "A Name", "What it does", [], [])!;
        var text = Share.One(draft.Flow);
        Assert.DoesNotContain("Ann Ash", text);
        Assert.DoesNotContain("Bo Cat", text);
        Assert.DoesNotContain("zz-list", text);
        Assert.Equal(4, draft.Flow.Cards.Count(c => c.Off));
        Assert.Equal("=5|dungeon", draft.Flow.Cards.Single(c => c.Type == CardType.Duty).Value);

        // A share code keeps the names, since you send it to someone yourself. The list it came from stays out.
        Assert.True(Share.TryRead(Share.Code([flow], out _), out var copy, out _));
        Assert.Equal("=Ann Ash|=Bo Cat", copy[0].Cards[0].Extra);
        Assert.Null(copy[0].Cards[0].ExtraListId);
    }

    [Fact]
    public void Chips_say_who_without_the_marks()
    {
        Assert.Equal("Tell from Ann Ash, Bo Cat", When(CardType.Tell, extra: "=Ann Ash|=Bo Cat").Label);
        Assert.Equal("Tell from Any of 4", When(CardType.Tell, extra: "=Ann Ash|=Bo Cat|=Cy Dee|=Di Elm").Label);
        Assert.Equal("Near Ann Ash", When(CardType.NearbyName, "=Ann Ash").Label);
        Assert.Equal("Character Ann Ash@Gilgamesh", When(CardType.Character, "Ann Ash@Gilgamesh").Label);
    }
}
