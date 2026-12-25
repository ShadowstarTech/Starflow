using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// Numbers and clocks you pick instead of type, and what the Party Finder Text card keeps.
public class PickerTests
{
    [Theory]
    [InlineData(">=10", "least", 10, 0, false, "10 or More")]
    [InlineData("<=4", "most", 4, 0, false, "4 or Less")]
    [InlineData("=0", "is", 0, 0, false, "0")]
    [InlineData("7", "is", 7, 0, false, "7")]
    [InlineData("5-12", "between", 5, 12, false, "5 to 12")]
    [InlineData("12-5", "between", 12, 5, false, "5 to 12")]
    [InlineData(">3", "over", 3, 0, false, "Over 3")]
    [InlineData("<50%", "under", 50, 0, true, "Under 50%")]
    [InlineData("20-40%", "between", 20, 40, true, "20 to 40%")]
    [InlineData("!=1", "not", 1, 0, false, "Not 1")]
    public void NumbersReadAsRules(string text, string way, int a, int b, bool percent, string says)
    {
        Assert.Equal(new NumberRule(way, a, b, percent), NumberRule.Parse(text));
        Assert.Equal(says, NumberRule.Say(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("packed")]
    [InlineData(">=")]
    [InlineData("-5")]
    [InlineData("on|off")]
    public void OtherTextIsLeftAlone(string text)
    {
        Assert.Null(NumberRule.Parse(text));
        Assert.Equal(text, NumberRule.Say(text));
    }

    // What the picker writes has to mean what it says it does.
    [Fact]
    public void WhatIsPickedIsWhatIsChecked()
    {
        var means = new Dictionary<string, Func<int, bool>>
        {
            ["least"] = n => n >= 5, ["most"] = n => n <= 5, ["is"] = n => n == 5, ["between"] = n => n is >= 5 and <= 9,
            ["over"] = n => n > 5, ["under"] = n => n < 5, ["not"] = n => n != 5,
        };
        Assert.Equal(NumberRule.Ways.Order(), means.Keys.Order());
        Assert.Equal(NumberRule.Ways.Length, NumberRule.WayNames.Length);
        foreach (var way in NumberRule.Ways)
        {
            var rule = new NumberRule(way, 5, way == NumberRule.Between ? 9 : 0);
            Assert.Equal(rule, NumberRule.Parse(rule.Write()));
            var share = rule with { Percent = true };
            Assert.Equal(share, NumberRule.Parse(share.Write()));
            for (var n = 0; n < 12; n++)
            {
                Assert.True(means[way](n) == Match.Number(n, rule.Write()), $"{rule.Write()} with {n}");
                Assert.True(means[way](n) == Eval.Stat(new Unit { Name = "Me", Hp = n * 10, MaxHp = 1000 }, "hp", share.Write()), $"{share.Write()} with {n}");
            }
        }
    }

    [Fact]
    public void ARangeWorksEitherWayRound()
    {
        Assert.True(Match.Number(7, "9-5"));
        Assert.False(Match.Number(4, "9-5"));
        Assert.Equal(new NumberRule("between", 8, 8), NumberRule.Parse(">=8")!.As("between"));
    }

    [Theory]
    [InlineData("18:00-06:00", 1080, 360, false, "18:00 to 06:00")]
    [InlineData("et 17-22", 1020, 1320, true, "17:00 to 22:00 Eorzea")]
    [InlineData("8:30-24:00", 510, 1440, false, "08:30 to 00:00")]
    public void ClocksReadAsRanges(string text, int from, int to, bool eorzea, string says)
    {
        Assert.Equal(new ClockRange(from, to, eorzea), ClockRange.Parse(text));
        Assert.Equal(says, ClockRange.Say(text));
    }

    // Every minute of the day has to come out the same after the picker has written it down.
    [Theory]
    [InlineData("18:00-06:00")]
    [InlineData("8:30-24:00")]
    [InlineData("et 0:00-7:45")]
    public void AClockKeepsItsHoursWhenSaved(string text)
    {
        var again = ClockRange.Parse(text)!.Write();
        for (var m = 0; m < 1440; m++) Assert.True(Match.Clock(m / 60, m % 60, text) == Match.Clock(m / 60, m % 60, again), $"{text} and {again} at {m / 60}:{m % 60:00}");
        Assert.Null(ClockRange.Parse("whenever"));
    }

    [Fact]
    public void PartyFinderTextFitsTheForm()
    {
        Assert.Equal("Friendly run, all welcome!", PartyFinderText.Fit("  Friendly run,\r\nall welcome! \u0002"));
        var wide = PartyFinderText.Fit(new string('é', 300));
        Assert.Equal(95, wide.Length);
        Assert.True(PartyFinderText.TooLong(new string('é', 96)));
        Assert.False(PartyFinderText.TooLong(new string('a', PartyFinderText.BytesMax)));
        // A letter made of two halves isn't cut in the middle.
        Assert.Equal(new string('a', 190), PartyFinderText.Fit(new string('a', 190) + "😀"));
    }

    [Fact]
    public void TheOtherChoicesAreKeptAndChecked()
    {
        var setup = new PartyFinderText.Setup(2, true, 6, false, true);
        Assert.Equal(setup, PartyFinderText.Read(PartyFinderText.Write(setup)));
        Assert.Equal("Practice, English and German, Beginners Welcome, One Player per Job", PartyFinderText.Say(setup));
        foreach (var bad in new[] { "", "hello", "goal=9 speaks=2", "goal=1 speaks=0", "goal=1 speaks=99", "goal=-1 speaks=2", "speaks=2" }) Assert.Null(PartyFinderText.Read(bad));
    }

    [Fact]
    public void TheDutyIsKeptAndChecked()
    {
        var duty = new PartyFinderText.Goal(5, 777, 2, 3, 1, [0x1ful, 0xfffffffffffffffful, 2]);
        var text = PartyFinderText.Join(new(1, false, 2, true, false), duty);
        Assert.Equal(new PartyFinderText.Setup(1, false, 2, true, false), PartyFinderText.Read(text));
        var back = PartyFinderText.ReadDuty(text)!;
        Assert.Equal(PartyFinderText.Write(duty), PartyFinderText.Write(back));
        Assert.Equal("Raids", PartyFinderText.Say(back));
        Assert.Null(PartyFinderText.ReadDuty("goal=1 speaks=2"));
        Assert.Null(PartyFinderText.Read(PartyFinderText.Join(null, duty)));
        Assert.Empty(PartyFinderText.ReadDuty("cat=14 duty=5 count=2 spots=8 parties=6 roles=1")!.Roles);
        foreach (var bad in new[] { "cat=16 duty=1 count=2 spots=8 parties=1", "cat=5 duty=70000 count=2 spots=8 parties=1", "cat=5 duty=1 count=9 spots=8 parties=1",
            "cat=5 duty=1 count=2 spots=9 parties=1", "cat=5 duty=1 count=2 spots=8 parties=2", "cat=5 duty=1 count=2 spots=2 parties=1 roles=1", "cat=5 duty=1 count=2 spots=1 parties=1 roles=zz" })
            Assert.Null(PartyFinderText.ReadDuty(bad));
    }

    [Fact]
    public void GearSetsAreFoundByNameFirst()
    {
        GearSets.GearSet[] sets = [new(1, "White Mage", "WHM", 700), new(2, "Fisher", "FSH", 690), new(5, "Heals", "WHM", 720)];
        Assert.Equal(2, GearSets.Find("2. Fisher", sets)?.Number);
        // Moved since the card was made.
        Assert.Equal(2, GearSets.Find("9. Fisher", sets)?.Number);
        Assert.Equal(5, GearSets.Find("5", sets)?.Number);
        Assert.Equal(1, GearSets.Find("white mage", sets)?.Number);
        // A job alone is its best set.
        Assert.Equal(5, GearSets.Find("WHM", sets)?.Number);
        Assert.Null(GearSets.Find("3. Gone", sets));
        Assert.Null(GearSets.Find("", sets));
    }

    [Fact]
    public void PickedAreasFishingHolesAndThingsMatchTheWholeName()
    {
        var world = new World
        {
            LoggedIn = true, Area = "Summerford", SubArea = "Summerford Farms",
            ThingSource = () => [new Thing("Round Garden Patch", "furniture", 3)],
            FishingSource = () => [new FishingHole("Rogue River", 0, 57)],
        };
        Assert.True(Eval.CardMatches(When(CardType.Area, "=Summerford Farms|=Costa del Sol"), world));
        Assert.False(Eval.CardMatches(When(CardType.Area, "=Farms"), world));
        Assert.True(Eval.CardMatches(When(CardType.Area, "farms"), world));
        Assert.True(Eval.CardMatches(When(CardType.NearThing, "=Oblong Garden Patch|=Round Garden Patch", "furniture"), world));
        Assert.False(Eval.CardMatches(When(CardType.NearThing, "=Garden Patch", "furniture"), world));
        Assert.True(Eval.CardMatches(When(CardType.FishingHole, "=Rogue River"), world));
        Assert.False(Eval.CardMatches(When(CardType.FishingHole, "=Rogue"), world));
        // Blank is any of them. A saved list that was emptied is none of them.
        Assert.True(Eval.CardMatches(When(CardType.NearThing, "", "furniture"), world));
        Assert.True(Eval.CardMatches(When(CardType.FishingHole, ""), world));
        foreach (var type in new[] { CardType.Area, CardType.NearThing, CardType.FishingHole })
            Assert.False(Eval.CardMatches(When(type, "=", type == CardType.NearThing ? "furniture" : ""), world), type);
    }

    [Fact]
    public void ARowIsFoundTheSameWithOrWithoutItsToken()
    {
        ListItem[] rows = [new("Mist", "Mist"), new("any", "Any", Alone: true), new("dungeon", "Dungeon", Word: true)];
        foreach (var row in rows)
            foreach (var exact in new[] { true, false })
                foreach (var part in new[] { "=Mist", "Mist", "=mist", "any", "=any", "dungeon", "=dungeon", "=", "x" })
                    Assert.Equal(ValueList.Token(row, exact).Equals(part, StringComparison.OrdinalIgnoreCase), ValueList.Is(row, part, exact));
    }

    private static Card When(string type, string value, string option = "") => new() { Section = Section.When, Type = type, Value = value, Option = option };
}
