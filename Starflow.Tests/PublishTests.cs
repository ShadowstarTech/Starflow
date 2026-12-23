using System;
using System.Collections.Generic;
using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class PublishTests
{
    private static readonly string[] People = ["Star Shadow@Gilgamesh", "Friend O'mine"];

    private static Card C(string type, string value = "", string option = "", string extra = "", Section section = Section.When) =>
        new() { Section = section, Type = type, Value = value, Option = option, Extra = extra };

    private static Card Do(string type, string value = "", string option = "", string extra = "") => C(type, value, option, extra, Section.Do);

    private static FlowItem Flow(params Card[] more)
    {
        var flow = new FlowItem { Name = "Busy", Notes = "for Star Shadow", Folder = "Star Shadow", Enabled = true };
        flow.Cards.Add(C(CardType.State, "InDuty"));
        flow.Cards.Add(Do(CardType.Online, "busy"));
        flow.Cards.AddRange(more);
        return flow;
    }

    private static PublishForm.Draft Make(FlowItem flow, bool tickAll = false, string name = "Busy in duties", string about = "Sets busy in a duty.") =>
        PublishForm.Make(flow, name, about, People, tickAll ? flow.Cards.Select(c => c.Id).ToList() : [])!;

    private static List<string> Stops(PublishForm.Draft draft, string credit = "") => PublishForm.Stops(draft, credit, People);

    [Fact]
    public void SettingsGoOutAsTheyAre()
    {
        var flow = Flow(C(CardType.Zone, "Limsa Lominsa"), C(CardType.Effect, "Well Fed", extra: "me"), C(CardType.Vitals, "<30%", "hp", "me"),
            Do(CardType.Setting, "SoundBgm", "System", "20"), Do(CardType.PluginControl, option: "yesalready"), Do(CardType.Command, "/gearset change 3"),
            Do(CardType.Lifestream, "home"), Do(CardType.Notice, "{zone}"), C(CardType.PluginRead, "AutoRetainer.PluginState.IsBusy", "on"));
        var draft = Make(flow);
        Assert.Empty(draft.LeftOut);
        Assert.Empty(draft.Typed);
        Assert.Empty(Stops(draft));
        Assert.DoesNotContain(draft.Flow.Cards, c => c.Off);
        Assert.Equal(flow.Cards.Select(c => c.Value), draft.Flow.Cards.Select(c => c.Value));
    }

    // Whatever holds a name, none of it is left in what goes out, ticked or not.
    [Fact]
    public void NoNameGetsOut()
    {
        Card[] cards =
        [
            C(CardType.Character, "Star Shadow@Gilgamesh"), C(CardType.NearbyName, "Some Body"), C(CardType.Target, "player", extra: "Some Body"),
            C(CardType.Chat, "hello Some Body", "tell", "Some Body"), C(CardType.Emote, "wave", "", "Some Body"), C(CardType.World, "Gilgamesh"), C(CardType.DataCenter, "Aether"),
            C(CardType.Housing, "House|Mist|5|12"), C(CardType.PluginSetting, "Foo", "on", "Characters/Some Body/Enabled"), C(CardType.PluginSetting, "Foo", "on", "x/star shadow"),
            C(CardType.PluginRead, "Foo.IsNear", "on", "Some Body"), C(CardType.PluginEvent, "Foo.Seen", "Some Body"),
            Do(CardType.Command, "/tell Some Body@Gilgamesh hi"), Do(CardType.Command, "/invite some body"), Do(CardType.Command, "/target somebody"), Do(CardType.Command, "/echo star shadow"),
            Do(CardType.Command, "/li Gilgamesh Mist w5 p12"), Do(CardType.Command, "/echo Mist ward 5 plot 12"), Do(CardType.Notice, "Hi Some Body"), Do(CardType.Speak, "Friend O'mine is here"),
            Do(CardType.SearchComment, "ask Some Body@Gilgamesh"), Do(CardType.Glamour, "Some Body night"), Do(CardType.PenumbraMod, "Some Body", "SomeBody dir"),
            Do(CardType.PenumbraCollection, "Some Body"), Do(CardType.Collection, "Some Body"), Do(CardType.Lifestream, "Gilgamesh"), Do(CardType.PluginCall, "Foo.Greet", extra: "Some Body"),
            Do(CardType.Webhook, "https://discord.com/api/webhooks/1/secret", extra: "{\"content\":\"Some Body\"}"),
        ];
        foreach (var card in cards)
        {
            card.Note = "note about Some Body";
            foreach (var tick in new[] { false, true })
            {
                var draft = Make(Flow(card), tick);
                var text = Share.One(draft.Flow);
                foreach (var secret in new[] { "Some Body", "SomeBody", "some body", "somebody", "Shadow", "shadow", "Gilgamesh", "Aether", "O'mine", "secret", "Mist", "w5" })
                    Assert.False(text.Contains(secret, StringComparison.Ordinal), $"{card.Type} {card.Value} still has {secret} (ticked: {tick})");
                Assert.True(draft.Flow.Cards[2].Off, card.Type);
                Assert.Empty(PublishForm.Private(draft.Flow));
            }
        }
    }

    [Fact]
    public void IdsAndHalfNamesStayBehind()
    {
        var draft = Make(Flow(C(CardType.PluginSetting, "Foo", "on", "Characters/18014449510753729/Enabled"), Do(CardType.PluginCall, "Foo.Set", extra: "18014449510753729")), true);
        Assert.DoesNotContain("18014449510753729", Share.One(draft.Flow));
        Assert.Equal(2, draft.LeftOut.Count);
        // Half a name is an ordinary word too, so it waits for a tick.
        var flow = Flow(Do(CardType.Command, "/foo shadow"), Do(CardType.PluginCall, "Foo.Greet", extra: "Someone"), C(CardType.PluginRead, "Foo.Who", "gilbert"));
        Assert.Equal(["/foo shadow", "Someone"], Make(flow).Typed.Select(t => t.Text));
        Assert.DoesNotContain("shadow", Share.One(Make(flow).Flow));
        Assert.Contains("shadow", Share.One(Make(flow, true).Flow));
    }

    [Fact]
    public void AChatCardWithoutItsSenderIsOff()
    {
        var card = Make(Flow(C(CardType.Chat, "", "tell", "Some Body"))).Flow.Cards[2];
        Assert.True(card.Off);
        Assert.Equal("tell", card.Option);
        Assert.Equal("", card.Extra);
    }

    [Fact]
    public void TypedTextOnlyGoesOutWhenTicked()
    {
        var flow = Flow(Do(CardType.Notice, "Welcome back, have a rest"), Do(CardType.Command, "/echo welcome back"));
        var draft = Make(flow);
        Assert.Equal(2, draft.Typed.Count);
        Assert.All(draft.Typed, t => Assert.Equal("", t.Why));
        Assert.DoesNotContain("elcome", Share.One(draft.Flow));
        draft = Make(flow, tickAll: true);
        Assert.Equal("Welcome back, have a rest", draft.Flow.Cards[2].Value);
        Assert.False(draft.Flow.Cards[2].Off);
        Assert.NotEmpty(Make(Flow(Do(CardType.Notice, new string('x', 200))), true).Typed[0].Why);
    }

    [Fact]
    public void TheOriginalIsLeftAlone()
    {
        var flow = Flow(C(CardType.Character, "Star Shadow"));
        var before = Share.One(flow);
        var draft = Make(flow);
        Assert.Equal(before, Share.One(flow));
        Assert.Equal("", draft.Flow.Folder);
        Assert.False(draft.Flow.Enabled);
        Assert.NotEqual(flow.Id, draft.Flow.Id);
        Assert.Equal("Sets busy in a duty.", draft.Flow.Notes);
    }

    [Fact]
    public void StopsWhatIsNotReady()
    {
        Assert.Empty(Stops(Make(Flow()), "nightowl"));
        Assert.NotEmpty(Stops(Make(Flow(), name: " ")));
        Assert.NotEmpty(Stops(Make(Flow(), about: "")));
        Assert.NotEmpty(Stops(Make(Flow(), about: "See https://example.com")));
        Assert.NotEmpty(Stops(Make(Flow(), name: "Star Shadow's flow")));
        Assert.NotEmpty(Stops(Make(Flow()), "Star Shadow"));
        Assert.NotEmpty(Stops(Make(Flow()), "Some Body"));
        Assert.NotEmpty(Stops(Make(Flow(Do(CardType.Command)))));
        var typedOnly = new FlowItem { Cards = [C(CardType.State, "InDuty"), Do(CardType.Notice, "hello there")] };
        Assert.NotEmpty(Stops(Make(typedOnly)));
        Assert.Empty(Stops(Make(typedOnly, true)));
        // A design is yours, but the flow is still worth sharing.
        Assert.Empty(Stops(Make(new FlowItem { Cards = [C(CardType.Weather, "Rain"), Do(CardType.Glamour, "Raincoat")] })));
    }

    [Theory]
    [InlineData(200, "https://docs.google.com/forms/d/e/abc/formResponse", true)]
    [InlineData(200, "https://docs.google.com/forms/d/e/abc/closedform", false)]
    [InlineData(200, "https://accounts.google.com/v3/signin", false)]
    [InlineData(400, "https://docs.google.com/forms/d/e/abc/formResponse", false)]
    public void KnowsWhenTheFormTookIt(int status, string landed, bool ok) => Assert.Equal(ok, PublishForm.Accepted(status, new Uri(landed)));
}
