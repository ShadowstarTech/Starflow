using System;
using System.Collections.Generic;
using Xunit;

namespace Starflow.Tests;

// Bags, gear, effects that run out, resets, and weather to come.
public sealed class BelongingsTests
{
    private static Card When(string type, string value = "", string option = "", string extra = "", int number = 0) =>
        new() { Section = Section.When, Type = type, Value = value, Option = option, Extra = extra, Number = number };

    private static World With(Belongings? mine) => new() { LoggedIn = true, BelongingsSource = () => mine };

    [Fact]
    public void BagsCountSlotsItemsAndGil()
    {
        var world = With(new Belongings { FreeSlots = 4, Gil = 1_200_000, Count = id => id == 5 ? 3 : id == 6 ? 40 : 0 });
        Assert.True(Eval.CardMatches(When(CardType.Bags, "<=5", Belongings.Free), world));
        Assert.False(Eval.CardMatches(When(CardType.Bags, "<=3"), world));
        Assert.True(Eval.CardMatches(When(CardType.Bags, ">=1000000", Belongings.Money), world));
        Assert.True(Eval.CardMatches(When(CardType.Bags, "<=5", Belongings.Item, "=5|=6"), world));
        var all = When(CardType.Bags, "<=5", Belongings.Item, "=5|=6");
        all.All = true;
        Assert.False(Eval.CardMatches(all, world));
        Assert.True(Eval.CardMatches(When(CardType.Bags, "=0", Belongings.Item, "=99"), world));
        // Nothing picked, or nothing loaded.
        Assert.False(Eval.CardMatches(When(CardType.Bags, "<=5", Belongings.Item), world));
        Assert.NotNull(Catalog.Missing(When(CardType.Bags, "<=5", Belongings.Item)));
        Assert.False(Eval.CardMatches(When(CardType.Bags, "<=5"), With(null)));
        Assert.Equal("items", SavedLists.Kind(all, ListField.Extra));
    }

    [Fact]
    public void GearWearsDownAndBonds()
    {
        var world = With(new Belongings { LowestDurability = 22, Bonded = 2, MostWorn = "Old Boots" });
        Assert.True(Eval.CardMatches(When(CardType.Gear, "<=30"), world));
        Assert.True(Eval.CardMatches(When(CardType.Gear, ">=2", Belongings.Bond), world));
        Assert.False(Eval.CardMatches(When(CardType.Gear, ">=3", Belongings.Bond), world));
        Assert.Contains("Old Boots", CardTable.Find(CardType.Gear)!.Now!(world, When(CardType.Gear)));
        Assert.Equal("Durability: 30% or Less", When(CardType.Gear, "<=30").Label);
    }

    [Fact]
    public void FoodRunningOut()
    {
        var me = new Unit { MaxHp = 10, Hp = 10, Effects = ["Well Fed", "Medicated", "Sprint"], Left = new() { ["Well Fed"] = 250, ["Medicated"] = 900 } };
        var world = new World { LoggedIn = true, Me = me };
        Assert.True(Eval.CardMatches(When(CardType.Effect, "Well Fed", number: 300), world));
        Assert.False(Eval.CardMatches(When(CardType.Effect, "Well Fed", number: 200), world));
        Assert.False(Eval.CardMatches(When(CardType.Effect, "Medicated", number: 300), world));
        Assert.False(Eval.CardMatches(When(CardType.Effect, "Sprint", number: 300), world));
        Assert.True(Eval.CardMatches(When(CardType.Effect, "Sprint"), world));
    }

    private static long Unix(string at) => DateTimeOffset.Parse(at + "Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeSeconds();

    // 2026-12-24 is a Thursday.
    [Theory]
    [InlineData("daily", "2026-12-24T14:52:00", "8 min")]
    [InlineData("daily", "2026-12-24T15:00:00", "1 d")]
    [InlineData("weekly", "2026-12-24T08:00:00", "5 d")]
    [InlineData("company", "2026-12-24T16:48:00", "3 h 12 min")]
    [InlineData("leves", "2026-12-24T11:00:30", "1 h")]
    [InlineData("ocean", "2026-12-24T13:01:00", "59 min")]
    [InlineData("gate", "2026-12-24T13:21:00", "19 min")]
    [InlineData("fashion", "2026-12-24T07:00:00", "1 d 1 h")]
    public void ResetsComeAroundOnTime(string key, string now, string left) => Assert.Equal(left, GameTimes.Until(key, Unix(now)));

    [Fact]
    public void ResetCardsComeUpAndOpen()
    {
        bool At(string key, string option, int minutes, string now) => GameTimes.Matches(When(CardType.GameTime, key, option, number: minutes), Unix(now));
        Assert.True(At("daily", GameTimes.Soon, 10, "2026-12-24T14:50:00"));
        Assert.False(At("daily", GameTimes.Soon, 10, "2026-12-24T14:49:00"));
        Assert.False(At("daily", GameTimes.Soon, 10, "2026-12-24T15:00:00"));
        Assert.True(At("daily", GameTimes.On, 10, "2026-12-24T15:09:00"));
        Assert.False(At("daily", GameTimes.On, 10, "2026-12-24T15:10:00"));
        // Boarding is open for 15 minutes, whatever the card says.
        Assert.True(At("ocean", GameTimes.On, 1, "2026-12-24T14:14:59"));
        Assert.False(At("ocean", GameTimes.On, 60, "2026-12-24T14:15:00"));
        Assert.True(At("fashion", GameTimes.On, 1, "2026-12-28T20:00:00"));
        Assert.False(At("fashion", GameTimes.On, 1, "2026-12-29T08:00:00"));
        Assert.True(At("weekly|gate", GameTimes.Soon, 5, "2026-12-24T14:55:00"));
        Assert.False(At("", GameTimes.Soon, 5, "2026-12-24T14:55:00"));
    }

    [Fact]
    public void WeatherComingUp()
    {
        var world = new World { LoggedIn = true, Weather = "Clear Skies", AheadSource = () => [("Fog", 8), ("Rain", 31)] };
        Assert.True(Eval.CardMatches(When(CardType.Weather, "Fog", Eval.Soon), world));
        Assert.False(Eval.CardMatches(When(CardType.Weather, "Rain", Eval.Soon), world));
        Assert.True(Eval.CardMatches(When(CardType.Weather, "Rain", Eval.Soon, number: 45), world));
        Assert.True(Eval.CardMatches(When(CardType.Weather, "/ra.n/", Eval.Soon, number: 45), world));
        Assert.False(Eval.CardMatches(When(CardType.Weather, "Fog"), world));
        Assert.True(Eval.CardMatches(When(CardType.Weather, "Clear Skies"), world));
        Assert.Equal("Weather Rain Within 45 min", When(CardType.Weather, "Rain", Eval.Soon, number: 45).Label);
    }
}
