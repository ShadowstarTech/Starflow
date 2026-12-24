using System.Linq;
using Xunit;

namespace Starflow.Tests;

public sealed class CardMovesTests
{
    private static FlowItem Flow(params (Section Section, string Type, string Value)[] cards)
    {
        var flow = new FlowItem();
        foreach (var (section, type, value) in cards) flow.Cards.Add(new Card { Section = section, Type = type, Value = value });
        return flow;
    }

    private static string Values(FlowItem flow, Section section) => string.Join(" ", flow.In(section).Select(c => c.Value));

    [Fact]
    public void DuplicateSitsRightAfterAndIsItsOwnCard()
    {
        var flow = Flow((Section.Do, CardType.Command, "/a"), (Section.When, CardType.State, "Mounted"), (Section.Do, CardType.Command, "/b"));
        flow.Cards[0].Note = "first";
        flow.Cards[0].WaitMs = 1500;
        var copy = CardMoves.Duplicate(flow, flow.Cards[0])!;
        Assert.Equal("/a /a /b", Values(flow, Section.Do));
        Assert.NotEqual(flow.Cards[0].Id, copy.Id);
        Assert.Equal(("first", 1500), (copy.Note, copy.WaitMs));
        copy.Value = "/c";
        Assert.Equal("/a /c /b", Values(flow, Section.Do));
    }

    [Fact]
    public void WhenAndUntilShareCardsAndSoDoDoAndAfter()
    {
        var when = new Card { Section = Section.When, Type = CardType.State };
        var run = new Card { Section = Section.Do, Type = CardType.Command };
        Assert.Equal([true, true, false, false], new[] { Section.When, Section.Until, Section.Do, Section.After }.Select(s => CardMoves.Fits(when, s)));
        Assert.Equal([false, false, true, true], new[] { Section.When, Section.Until, Section.Do, Section.After }.Select(s => CardMoves.Fits(run, s)));
        Assert.Null(CardMoves.Paste(new FlowItem(), when, Section.Do));
    }

    [Fact]
    public void MoveKeepsTheCardAndGoesToTheEnd()
    {
        var flow = Flow((Section.When, CardType.State, "Mounted"), (Section.Until, CardType.State, "InCombat"));
        var card = flow.Cards[0];
        card.Not = true;
        CardMoves.MoveTo(flow, card, Section.Until);
        Assert.Empty(flow.In(Section.When));
        Assert.Same(card, flow.In(Section.Until)[1]);
        Assert.True(card.Not);
        CardMoves.MoveTo(flow, card, Section.Do);
        Assert.Equal(Section.Until, card.Section);
    }

    [Fact]
    public void PasteWorksInAnotherFlowAndJoinsARandomPick()
    {
        var from = Flow((Section.Do, CardType.Command, "/wave"));
        var copied = from.Cards[0].Copy();
        from.Cards[0].Value = "/changed";
        var to = Flow((Section.After, CardType.Command, "/bow"), (Section.After, CardType.Command, "/cheer"));
        foreach (var card in to.Cards) card.Pick = "A";
        CardMoves.Paste(to, copied, Section.After);
        CardMoves.Paste(to, copied, Section.Do);
        Assert.Equal("/bow /cheer /wave", Values(to, Section.After));
        Assert.Equal("A", to.In(Section.After)[2].Pick);
        Assert.Equal(string.Empty, to.In(Section.Do)[0].Pick);
        Assert.Equal(4, to.Cards.Select(c => c.Id).Distinct().Count());
    }
}
