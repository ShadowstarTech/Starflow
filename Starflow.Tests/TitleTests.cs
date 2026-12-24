using System.Numerics;
using System.Text.Json;
using Xunit;

namespace Starflow.Tests;

public sealed class TitleTests
{
    private static readonly World Here = new() { LoggedIn = true, JobName = "White Mage" };

    private static Card Of(string text, string extra = "", string option = Titles.Own, bool above = true) =>
        new() { Section = Section.Do, Type = CardType.Title, Value = text, Extra = extra, Option = option, Flag = above };

    [Fact]
    public void WordsAreFilledCutAndCleaned()
    {
        Assert.Equal("the White Mage", Titles.Of(Of(" the {jobname}\n"), Here).Text);
        Assert.Equal(Titles.Max, Titles.Of(Of(new string('x', 60)), Here).Text.Length);
        // A symbol that takes two characters is not cut in half.
        Assert.Equal(new string('x', 31), Titles.Clean(new string('x', 31) + "\U0001F31F" + "yy"));
        Assert.NotNull(Catalog.Missing(Of(" ")));
    }

    [Fact]
    public void ColorsGoThereAndBack()
    {
        Assert.Equal((new Vector3(1, 0, 0), null), Titles.Colors("FF0000|"));
        Assert.Equal((null, new Vector3(0, 0, 1)), Titles.Colors("|0000ff"));
        Assert.Equal((null, null), Titles.Colors("red"));
        Assert.Equal((null, null), Titles.Colors(null));
        Assert.Equal("FF0000|0000FF", Titles.Pack(new Vector3(1, 0, 0), new Vector3(0, 0, 2)));
        Assert.Equal(string.Empty, Titles.Pack(null, null));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("FF8000|", false)]
    [InlineData("|3399CC", true)]
    [InlineData("FF8000|3399CC", false)]
    public void TheOldTitleIsKeptWhole(string extra, bool above)
    {
        var look = Titles.Of(Of("a | b", extra, above: above), Here);
        Assert.Equal(look, Titles.Kept(Titles.Keep(look)));
        Assert.Null(Titles.Kept(Titles.Keep(null)));
    }

    // The fields Honorific's TitleData has.
    [Fact]
    public void HonorificGetsItsOwnShape()
    {
        using var doc = JsonDocument.Parse(Titles.ToHonorific(Titles.Of(Of("Say \"Hi\"", "FF0000|"), Here)));
        Assert.Equal("Say \"Hi\"", doc.RootElement.GetProperty("Title").GetString());
        Assert.True(doc.RootElement.GetProperty("IsPrefix").GetBoolean());
        Assert.Equal(1, doc.RootElement.GetProperty("Color").GetProperty("X").GetSingle());
        Assert.False(doc.RootElement.TryGetProperty("Glow", out _));
        Assert.Equal("Say \"Hi\"", Titles.FromHonorific(doc.RootElement.GetRawText()));
        Assert.Equal(string.Empty, Titles.FromHonorific("{\"Title\":null}"));
        Assert.Equal(string.Empty, Titles.FromHonorific("not json"));
        Assert.Equal(string.Empty, Titles.FromHonorific(string.Empty));
    }

    [Fact]
    public void EachWayHasItsOwnSlot()
    {
        Assert.Equal("title", Engine.SlotKey(Of("a")));
        Assert.Equal("title:honorific", Engine.SlotKey(Of("a", option: Titles.Honorific)));
        Assert.Empty(Catalog.PluginsOf(Of("a")));
        Assert.Equal(["Honorific"], Catalog.PluginsOf(Of("a", option: Titles.Honorific)));
    }
}
