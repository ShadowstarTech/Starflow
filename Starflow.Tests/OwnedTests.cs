using System;
using System.Collections.Generic;
using Xunit;

namespace Starflow.Tests;

// Minions, mounts, and fashion accessories: which one a card means, and changing one for another.
public sealed class OwnedTests
{
    private static readonly List<(uint Id, string Name)> Mine = [(1, "Company Chocobo"), (5, "Legacy Chocobo"), (9, "Ahriman"), (10, "Parasol"), (11, "Gold Parasol")];

    private static uint? Choose(string option, string value, uint now, Func<int, int> roll, out string error) =>
        OwnedPick.Choose(Mine, new Card { Type = CardType.MountUse, Option = option, Value = value }, now, "mount", roll, out error)?.Id;

    [Fact]
    public void OneByNameTakesTheExactNameFirst()
    {
        Assert.Equal(10u, Choose(OwnedPick.Summon, "parasol", 0, _ => 0, out _));
        Assert.Equal(11u, Choose(OwnedPick.Summon, "gold", 0, _ => 0, out _));
        Assert.Null(Choose(OwnedPick.Summon, "Behemoth", 0, _ => 0, out var error));
        Assert.Equal("You have no mount called Behemoth.", error);
    }

    [Fact]
    public void ARandomOneIsNotTheOneThatIsOut()
    {
        for (var i = 0; i < 4; i++) Assert.NotEqual(9u, Choose(OwnedPick.Random, "", 9, _ => i, out _));
        Assert.Equal(5u, Choose(OwnedPick.Random, "Company Chocobo | Legacy Chocobo", 1, n => n - 1, out _));
        Assert.Equal(9u, Choose(OwnedPick.Random, "Ahriman", 9, _ => 0, out _));
    }

    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void ASwapPutsTheOldOneAwayFirst()
    {
        var swap = new OwnedSwap(5, At(0), 1);
        Assert.Equal(OwnedSwap.Next.PutAway, swap.Step(1, false, At(0)));
        Assert.Equal(OwnedSwap.Next.Wait, swap.Step(1, false, At(3)));
        Assert.Equal(OwnedSwap.Next.Wait, swap.Step(0, false, At(3.5)));
        Assert.Equal(OwnedSwap.Next.BringOut, swap.Step(0, true, At(4)));
        Assert.Equal(OwnedSwap.Next.Done, swap.Step(5, true, At(5)));
    }

    [Fact]
    public void ASwapGivesUp()
    {
        var swap = new OwnedSwap(0, At(0), 2);
        Assert.Equal(OwnedSwap.Next.PutAway, swap.Step(1, false, At(0)));
        Assert.Equal(OwnedSwap.Next.Wait, swap.Step(1, false, At(1)));
        Assert.Equal(OwnedSwap.Next.PutAway, swap.Step(1, false, At(2.5)));
        Assert.Equal(2, swap.Tries);
        Assert.Equal(OwnedSwap.Next.Wait, swap.Step(1, false, At(6)));
        Assert.Equal(OwnedSwap.Next.GaveUp, swap.Step(1, false, At(9)));
    }

    [Theory]
    [InlineData(CardType.Minion, "Random Minion", "minion")]
    [InlineData(CardType.MountUse, "Random Mount", "mount")]
    [InlineData(CardType.AccessoryUse, "Random Fashion Accessory", "accessory")]
    public void TheThreeCardsAreAlike(string type, string label, string slot)
    {
        var card = Catalog.Make(Section.Do, type);
        Assert.Equal(label, card.Label);
        Assert.Null(Catalog.Missing(card));
        Assert.Equal(slot, Engine.SlotKey(card));
        card.Value = "A | B";
        Assert.Equal(label + " from a List", card.Label);
        (card.Option, card.Value) = (OwnedPick.Summon, "");
        Assert.NotNull(Catalog.Missing(card));
    }
}
