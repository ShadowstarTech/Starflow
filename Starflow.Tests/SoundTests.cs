using System.Linq;
using Xunit;

namespace Starflow.Tests;

public sealed class SoundTests
{
    private const string Path = @"C:\Users\Someone\Music\bell.wav";

    private static Card Of(string kind, string value = "", int number = 1) => new() { Section = Section.Do, Type = CardType.Sound, Option = kind, Value = value, Number = number };

    [Fact]
    public void AnOlderCardIsStillAChatSound()
    {
        Assert.Equal(Sounds.Chat, Sounds.Kind(Of(string.Empty, number: 7)));
        Assert.Equal("Sound <se.7>", Of(string.Empty, number: 7).Label);
        Assert.NotNull(Catalog.Missing(Of(string.Empty, number: 17)));
    }

    [Fact]
    public void MenuSoundsLeaveOutTheOnesThatLoopOrAreEmpty()
    {
        foreach (var number in new[] { 0, 19, 21, 37, 52, 56, 72, 80 }) Assert.NotNull(Catalog.Missing(Of(Sounds.Ui, number: number)));
        Assert.All(Sounds.Menu, n => Assert.Null(Catalog.Missing(Of(Sounds.Ui, number: n))));
    }

    [Theory]
    [InlineData(Path, true)]
    [InlineData(@"d:/sounds/A Bell.MP3", true)]
    [InlineData("", false)]
    [InlineData("bell.wav", false)]
    [InlineData(@"C:bell.wav", false)]
    [InlineData(@"\\server\share\bell.wav", false)]
    [InlineData(@"\\?\C:\bell.wav", false)]
    [InlineData("//server/bell.wav", false)]
    [InlineData("https://example.com/bell.wav", false)]
    [InlineData(@"C:\bell.wav"" alias x type waveaudio.wav", false)]
    [InlineData(@"C:\bell.txt:hidden.wav", false)]
    [InlineData(@"C:\bell.exe", false)]
    public void OnlyASoundFileOnThisPc(string path, bool fine)
    {
        Assert.Equal(fine, Sounds.Problem(path) is null);
        Assert.Equal(fine, Catalog.Missing(Of(Sounds.File, path)) is null);
    }

    [Fact]
    public void ThePathStaysHome()
    {
        var flow = new FlowItem { Name = "Bell", Cards = [new Card { Section = Section.When, Type = CardType.State, Value = "InDuty" }, Of(Sounds.File, Path, 40)] };
        var code = Share.Code([flow], out var blanked);
        Assert.Equal(1, blanked);
        Assert.True(Share.TryRead(code, out var back, out _));
        Assert.Equal(string.Empty, back[0].Cards[1].Value);
        Assert.Equal(40, back[0].Cards[1].Number);
        Assert.Equal(Path, flow.Cards[1].Value);

        var draft = PublishForm.Make(flow, "Bell", "Rings a bell.", [], flow.Cards.Select(c => c.Id).ToList())!;
        Assert.Contains("bell.wav", Assert.Single(draft.LeftOut));
        Assert.DoesNotContain("bell.wav", Share.One(draft.Flow));
        Assert.True(draft.Flow.Cards[1].Off);
    }

    [Fact]
    public void ChangingTheKindStartsOver()
    {
        var card = Of(Sounds.File, Path, 40);
        Sounds.Change(card, Sounds.Ui);
        Assert.Equal((string.Empty, null), (card.Value, Catalog.Missing(card)));
        Sounds.Change(card, Sounds.File);
        Assert.Equal(Sounds.VolumeUsual, Sounds.Volume(card));
        Sounds.Change(card, Sounds.Stop);
        Assert.Null(Catalog.Missing(card));
    }
}
