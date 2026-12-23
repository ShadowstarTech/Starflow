using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class PublishTests
{
    private static FlowItem Flow(params Card[] more)
    {
        var flow = new FlowItem { Name = "Busy", Notes = "mine", Folder = "Main Alt", Enabled = true };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "InDuty" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Online, Value = "busy" });
        flow.Cards.AddRange(more);
        return flow;
    }

    private static FlowItem Copy(FlowItem flow, string name = "Busy in duties", string about = "Sets busy in a duty.") => PublishForm.Copy(flow, name, about)!;

    [Fact]
    public void TheCopyIsCleanAndTheOriginalIsLeftAlone()
    {
        var flow = Flow(new Card { Section = Section.After, Type = CardType.Webhook, Value = "https://discord.com/api/webhooks/1/abc" });
        var copy = Copy(flow);
        Assert.Equal("Busy in duties", copy.Name);
        Assert.Equal("Sets busy in a duty.", copy.Notes);
        Assert.Equal(string.Empty, copy.Folder);
        Assert.False(copy.Enabled);
        Assert.NotEqual(flow.Id, copy.Id);
        Assert.DoesNotContain("discord.com", Share.One(copy));
        Assert.True(copy.Cards[2].Off);
        Assert.Empty(PublishForm.Stops(copy));
        Assert.Equal("Main Alt", flow.Folder);
        Assert.Contains("webhooks", flow.Cards[2].Value);
    }

    [Fact]
    public void StopsWhatIsNotReady()
    {
        Assert.NotEmpty(PublishForm.Stops(Copy(Flow(), name: " ")));
        Assert.NotEmpty(PublishForm.Stops(Copy(Flow(), about: "")));
        Assert.NotEmpty(PublishForm.Stops(Copy(Flow(), about: "See https://example.com")));
        Assert.NotEmpty(PublishForm.Stops(Copy(Flow(new Card { Section = Section.Do, Type = CardType.Command }))));
        Assert.NotEmpty(PublishForm.Stops(Copy(Flow(new Card { Section = Section.Do, Type = CardType.Command, Value = "/echo https://discord.com/api/webhooks/1/a" }))));
        var webhookOnly = new FlowItem();
        webhookOnly.Cards.Add(new Card { Section = Section.Do, Type = CardType.Webhook, Value = "https://example.com/x" });
        Assert.NotEmpty(PublishForm.Stops(Copy(webhookOnly)));
    }

    [Fact]
    public void PointsOutPersonalDetails()
    {
        string[] mine = ["Star Shadow@Gilgamesh"];
        Assert.Empty(PublishForm.Look(Copy(Flow()), mine));
        int Looks(Card card) => PublishForm.Look(Copy(Flow(card)), mine).Count;
        Assert.Equal(1, Looks(new Card { Type = CardType.Character, Value = "Other Person" }));
        Assert.Equal(1, Looks(new Card { Section = Section.Do, Type = CardType.Notice, Value = "Hi star shadow" }));
        Assert.Equal(1, Looks(new Card { Type = CardType.Chat, Option = "tell", Extra = "Some One" }));
        Assert.Equal(0, Looks(new Card { Type = CardType.Chat, Option = "tell", Value = "hello" }));
        Assert.Equal(1, Looks(new Card { Section = Section.Do, Type = CardType.Command, Value = "/tell Some One hi" }));
        Assert.Equal(1, Looks(new Card { Type = CardType.Housing, Value = "Mist w5 p12" }));
    }

    [Fact]
    public void TheBodyCarriesAFlowThatReadsBack()
    {
        var body = JsonSerializer.Deserialize<Dictionary<string, string>>(PublishForm.Body(Copy(Flow()), " Star ", "0.0.4.0"))!;
        Assert.Equal("Busy in duties", body["name"]);
        Assert.Equal("Star", body["author"]);
        Assert.True(Share.TryRead(body["code"], out var flows, out _));
        Assert.Equal(2, flows.Single().Cards.Count);
    }

    [Fact]
    public void ReadsTheAnswer()
    {
        Assert.True(PublishForm.TryAnswer("{\"ok\":true,\"message\":\"Sent.\"}", out var ok, out var message));
        Assert.True(ok);
        Assert.Equal("Sent.", message);
        Assert.False(PublishForm.TryAnswer("<html>502</html>", out _, out _));
        Assert.False(PublishForm.TryAnswer(null, out _, out _));
    }
}
