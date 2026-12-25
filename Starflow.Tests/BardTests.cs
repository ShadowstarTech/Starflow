using Xunit;

namespace Starflow.Tests;

public sealed class BardTests
{
    [Fact]
    public void OnlyTheClosestBardCounts()
    {
        BardSpots.Bard[] bards = [new(0, 0, 0, true), new(1, 0, 0, false)];
        Assert.True(BardSpots.Mutes(0.1f, 1.2f, 0, bards));
        Assert.False(BardSpots.Mutes(0.9f, 1.2f, 0, bards));
        // Nobody there.
        Assert.False(BardSpots.Mutes(5, 0, 5, bards));
        Assert.False(BardSpots.Mutes(0, 0, 0, []));
    }

    [Fact]
    public void MenuSoundsTakeYourNames()
    {
        try
        {
            Sounds.Name(30, " Bell | one ");
            Assert.Equal("30, Bell   one", Sounds.MenuName(30));
            Assert.Equal("Sound: Bell   one", new Card { Section = Section.Do, Type = CardType.Sound, Option = Sounds.Ui, Number = 30 }.Label);
            Sounds.Name(30, " ");
            Assert.Equal("30", Sounds.MenuName(30));
        }
        finally { Sounds.Own.Clear(); }
    }
}
