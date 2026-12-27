using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Glamour Item, Temporary Moodle, Moodle Change, and the nameplate cards.
public class LookTests
{
    private static Card Item(string value, string kind = Outfit.Item, string dyes = "") => new() { Section = Section.Do, Type = CardType.GlamourItem, Option = "body", Extra = kind, Value = value, Detail = dyes };

    [Fact]
    public void A_glamour_item_goes_on_with_its_dyes()
    {
        var (now, real) = (new Worn(10, 1, 2), new Worn(20, 3, 4));
        Worn? Next(Card card) => Outfit.Next(card, now, real, [7, 8], n => n - 1);
        Assert.Equal(new Worn(5057, 1, 2), Next(Item("=5057")));
        Assert.Equal(new Worn(5057, 0, 2), Next(Item("=5057", dyes: "0,")));
        Assert.Equal(new Worn(10, 1, 9), Next(Item("", Outfit.Dye, ",9")));
        Assert.Equal(new Worn(10, 8, 2), Next(Item("", Outfit.Dye, "?,")));
        Assert.Equal(real, Next(Item("", Outfit.Real)));
        Assert.Equal(new Worn(0, 0, 0), Next(Item("", Outfit.Nothing)));
        Assert.Null(Next(Item("")));
        Assert.Null(Next(Item("", Outfit.Dye)));
    }

    [Fact]
    public void What_was_worn_is_read_back()
    {
        var worn = new Worn(4294967164, 0, 12);
        Assert.Equal(worn, Worn.Read(worn.ToString()));
        Assert.Null(Worn.Read("on"));
        Assert.Equal(0ul, Outfit.GlassesNumber(844424946909184));
        Assert.Equal(12ul, Outfit.GlassesNumber(12));
    }

    [Fact]
    public void Each_place_is_put_back_by_itself()
    {
        Assert.Equal("look:body", Engine.SlotKey(Item("=1")));
        Assert.Equal("look:weapon", Engine.SlotKey(new Card { Type = CardType.GlamourShow, Option = "weapon" }));
        Assert.All(Outfit.Places, p => Assert.NotEqual("your look", Outfit.SlotName(Outfit.Slot + p.Key)));
        Assert.Equal("Hide Weapon", Outfit.Chip(new Card { Type = CardType.GlamourShow, Option = "weapon", Flag = false }));
    }

    [Fact]
    public void A_moodle_design_survives_the_card_and_a_saved_copy()
    {
        var look = new MoodleLook { Icons = [216010, 216020], Title = "Battery", About = "Going down", Type = 1, Stacks = 3, Seconds = 90, Effect = "dk04", ClickOff = true };
        var card = new Card { Section = Section.Do, Type = CardType.MoodleMade };
        Assert.Equal("icon", MadeMoodles.Gap(card));
        MadeMoodles.Put(card, look);
        Assert.Null(MadeMoodles.Gap(card));
        foreach (var read in new[] { MadeMoodles.Read(card), MadeMoodles.Load(MadeMoodles.Save(card))! })
        {
            Assert.Equal(look.Icons, read.Icons);
            Assert.Equal(look, read with { Icons = look.Icons });
        }
        Assert.Contains("\"Minutes\":1,\"Seconds\":30", MadeMoodles.ForMoodles(look, Guid.Empty));
        Assert.Null(MadeMoodles.Load("not a design"));
    }

    [Fact]
    public void A_random_title_can_bring_its_own_description()
    {
        var card = new Card { Section = Section.Do, Type = CardType.MoodleMade, Value = "Sleepy :: Needs a nap", Option = "Usual", Extra = "icon=216010,216020" };
        var look = MadeMoodles.Filled(card, new World(), n => n - 1);
        Assert.Equal(("Sleepy", "Needs a nap", 216020), (look.Title, look.About, look.Icons.Single()));
        card.Value = "Awake";
        Assert.Equal("Usual", MadeMoodles.Read(card).About);
    }

    [Fact]
    public void Moodle_changes_are_told_apart()
    {
        var at = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var changes = new MoodleChanges();
        // The first look only learns what is there.
        Assert.Empty(changes.See([("a", "Battery", 1, 0), ("b", "Buff", 1, 30)], at));
        Assert.Equal([("stacks", "Battery"), ("on", "New")], changes.See([("a", "Battery", 2, 0), ("b", "Buff", 1, 30), ("c", "New", 1, 0)], at.AddSeconds(10)));
        Assert.Equal([("ended", "Buff"), ("off", "New")], changes.See([("a", "Battery", 2, 0)], at.AddSeconds(30)));
        changes.Rest();
        Assert.Empty(changes.See([], at.AddSeconds(31)));
    }

    [Fact]
    public void A_moodle_change_card_goes_by_what_and_which()
    {
        var world = new World { Happened = [new Moment(Moments.Moodle, "on", "Battery 80%", 2)] };
        bool Fits(string what, string title) => Eval.CardMatches(new Card { Type = CardType.MoodleMoment, Option = what, Value = title, Number = 5 }, world);
        Assert.True(Fits("on", "") && Fits("any", "battery") && Fits("on", "=Battery 80%"));
        Assert.False(Fits("off", "") || Fits("on", "=Battery"));
    }

    [Fact]
    public void Nameplate_cards_say_what_is_missing()
    {
        var mark = new Card { Type = CardType.PlateMark, Option = PlateCards.Named };
        Assert.Equal("name", PlateCards.Gap(mark));
        mark.Extra = "=Ann Ash";
        Assert.Equal("color, icon, or note", PlateCards.Gap(mark));
        mark.Detail = "FF0000|";
        Assert.Null(PlateCards.Gap(mark));
        Assert.Equal(PlateCards.WhoKeys.Length, PlateCards.WhoNames.Length);
        Assert.Equal("plate-title", PlateCards.SlotOf(new Card { Type = CardType.PlatePart }));
        Assert.Equal(PlateCards.TextMax, PlateCards.Clean(new string('a', 80)).Length);
    }
}
