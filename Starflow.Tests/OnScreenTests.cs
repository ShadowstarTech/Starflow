using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// Quick Buttons, the server info bar text, and dragging cards.
public sealed class OnScreenTests : IDisposable
{
    public void Dispose() => FlowSwitch.FlowById = _ => null;

    [Fact]
    public void AButtonIsAddedChangedAndTakenAway()
    {
        var all = new List<QuickButton>();
        QuickButtons.Set(all, "a", QuickButtons.Run);
        QuickButtons.Set(all, "folder:Raid", QuickButtons.Run);
        Assert.Equal([QuickButtons.Run, QuickButtons.Switch], all.Select(q => q.Act));
        QuickButtons.Set(all, "a", QuickButtons.Switch);
        Assert.Equal(QuickButtons.Switch, all[0].Act);
        QuickButtons.Move(all, all[0], 1);
        QuickButtons.Move(all, all[1], 1);
        Assert.Equal(["folder:Raid", "a"], all.Select(q => q.Target));
        QuickButtons.Set(all, "a", QuickButtons.Switch);
        Assert.Single(all);
    }

    [Fact]
    public void ButtonsFollowRenamedFoldersAndHideWhatIsGone()
    {
        List<QuickButton> all = [new() { Target = "folder:Raid/Sound" }, new() { Target = "folder:Raids" }, new() { Target = "here" }, new() { Target = "gone" }];
        QuickButtons.Repath(all, "Raid", "Duties/Raid Night");
        Assert.Equal("folder:Duties/Raid Night/Sound", all[0].Target);
        Assert.Equal("folder:Raids", all[1].Target);
        FlowSwitch.FlowById = id => id == "here" ? new FlowItem { Id = "here" } : null;
        Assert.Equal(["folder:Duties/Raid Night/Sound", "here"], QuickButtons.Shown(all, ["duties/raid night/sound"]).Select(q => q.Target));
        Assert.Equal(4, all.Count);
    }

    [Fact]
    public void TheInfoBarStaysShort()
    {
        Assert.Equal("Flows: 0", InfoText.For([], "x").Text);
        Assert.Equal("Flow: Raid Night", InfoText.For(["Raid Night"], "x").Text);
        Assert.Equal("Flows: 1", InfoText.For([new string('a', 60)], "x").Text);
        var (text, tip) = InfoText.For([.. Enumerable.Range(1, 20).Select(i => "Flow " + i)], "How");
        Assert.Equal("Flows: 20", text);
        Assert.Contains("and 5 more", tip);
        Assert.EndsWith("How", tip);
    }

    [Fact]
    public void CardsLandWhereTheyAreDropped()
    {
        Card C(Section s, string v) => new() { Section = s, Type = s is Section.When or Section.Until ? CardType.Zone : CardType.Command, Value = v };
        var flow = new FlowItem { Cards = [C(Section.When, "a"), C(Section.Do, "x"), C(Section.When, "b"), C(Section.When, "c"), C(Section.Until, "u")] };
        string Order(Section s) => string.Concat(flow.In(s).Select(c => c.Value));
        Card Of(string v) => flow.Cards.Single(c => c.Value == v);

        Assert.True(CardMoves.Place(flow, Of("c"), Section.When, Of("a")));
        Assert.Equal("cab", Order(Section.When));
        // Where it already is, and where it doesn't fit.
        Assert.False(CardMoves.Place(flow, Of("c"), Section.When, Of("a")));
        Assert.False(CardMoves.Place(flow, Of("b"), Section.When, null));
        Assert.False(CardMoves.Place(flow, Of("x"), Section.When, null));
        Assert.False(CardMoves.Place(flow, Of("a"), Section.When, Of("a")));

        Assert.True(CardMoves.Place(flow, Of("a"), Section.Until, Of("u")));
        Assert.Equal(("cb", "au", "x"), (Order(Section.When), Order(Section.Until), Order(Section.Do)));
        CardMoves.MoveTo(flow, Of("x"), Section.After);
        Assert.Equal("x", Order(Section.After));
    }
}
