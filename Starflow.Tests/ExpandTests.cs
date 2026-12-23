using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public class ExpandTests
{
    private static World With(params EmoteLine[] lines) => new() { Emotes = lines.ToList() };

    private static Card Emote(string who, string names = "", string from = "", int seconds = 5)
    {
        var card = Catalog.Make(Section.When, CardType.Emote);
        card.Option = who;
        card.Value = names;
        card.Extra = from;
        card.Number = seconds;
        return card;
    }

    [Fact]
    public void EmoteOnMeMatchesNameCommandAndSender()
    {
        var world = With(new EmoteLine("Hug", "hug", "Ari Star", OnMe: true, ByMe: false, AgeSec: 2));
        Assert.True(Eval.CardMatches(Emote("on-me"), world));
        Assert.True(Eval.CardMatches(Emote("on-me", "Dance | /hug"), world));
        Assert.True(Eval.CardMatches(Emote("on-me", "hug", "Ari Star"), world));
        Assert.False(Eval.CardMatches(Emote("on-me", "dance"), world));
        Assert.False(Eval.CardMatches(Emote("on-me", "hug", "Someone Else"), world));
        Assert.False(Eval.CardMatches(Emote("by-me"), world));
        Assert.False(Eval.CardMatches(Emote("on-me", seconds: 1), world));
    }

    [Fact]
    public void EmoteByMeAndNearby()
    {
        var mine = With(new EmoteLine("Dance", "dance", "Me Myself", OnMe: false, ByMe: true, AgeSec: 1));
        Assert.True(Eval.CardMatches(Emote("by-me", "dance"), mine));
        Assert.False(Eval.CardMatches(Emote("near"), mine));
        Assert.False(Eval.CardMatches(Emote("on-me"), mine));

        var other = With(new EmoteLine("Wave", "wave", "Ari Star", OnMe: false, ByMe: false, AgeSec: 1));
        Assert.True(Eval.CardMatches(Emote("near", "wave"), other));
        Assert.False(Eval.CardMatches(Emote("on-me"), other));
        Assert.Equal("Ari Star", Tokens.Fill("{emoter}", With(new EmoteLine("Hug", "hug", "Ari Star", true, false, 1))));
    }

    [Fact]
    public void NewCardsAreListedLabelledAndChecked()
    {
        Assert.Contains(Catalog.For(Section.When), d => d.Type == CardType.Emote);
        Assert.Contains(Catalog.For(Section.Do), d => d.Type == CardType.Speak);
        Assert.Contains(Catalog.For(Section.Do), d => d.Type == CardType.PluginControl);
        Assert.Contains("PluginBusy", Catalog.States);
        Assert.True(CardType.IsReactive(CardType.Emote));
        Assert.True(CardType.IsSlotted(Catalog.Make(Section.Do, CardType.PluginControl)));

        var control = Catalog.Make(Section.Do, CardType.PluginControl);
        Assert.Null(Catalog.Missing(control));
        Assert.Equal("YesAlready Off", Catalog.Label(control));
        control.Option = "pandora-feature";
        Assert.Equal("feature name", Catalog.Missing(control));

        var speak = Catalog.Make(Section.Do, CardType.Speak);
        speak.Value = "";
        Assert.Equal("text to say", Catalog.Missing(speak));
        Assert.Equal(CardType.Speak, Catalog.Search(Section.Do, "out loud")[0].Type);
    }

    [Fact]
    public void BusyStateHoldsAndNamesPlugins()
    {
        var world = new World { BusyPlugins = ["Artisan", "vnavmesh"] };
        Assert.Equal("Artisan, vnavmesh", Tokens.Fill("{busy}", world));
    }
}
