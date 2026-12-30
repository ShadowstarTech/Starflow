using System.Linq;
using Starflow;
using Xunit;

namespace Starflow.Tests;

public class SpeedTests
{
    [Fact]
    public void OnlyRealStallsAreKeptWithTheLongestFirst()
    {
        Stalls.Clear();
        Stalls.Add("Quick", 3);
        Assert.Equal("None longer than a blink.", Stalls.Say(Stalls.Longest()));
        Stalls.Add("Drawing", 250);
        Stalls.Add("Checking", 40);
        Stalls.Add("Checking", 300);
        Assert.Equal("Checking 300 ms (2 times), Drawing 250 ms.", Stalls.Say(Stalls.Longest()));
        Stalls.Clear();
    }

    [Fact]
    public void CostsAreEvenedOutAndSorted()
    {
        var (one, two) = (new FlowItem { Name = "One" }, new FlowItem { Name = "Two" });
        var costs = new FlowCosts();
        costs.Add(one.Id, 1);
        costs.Add(one.Id, 2);
        costs.Add(two.Id, 5);
        Assert.Equal(1.1, costs.Of(one.Id), 3);
        Assert.Equal(["Two", "One"], costs.Top([one, two], 5).Select(c => c.Flow.Name));
        Assert.Single(costs.Top([one], 5));
        costs.Forget(two.Id);
        Assert.Equal(0, costs.Of(two.Id));
    }

    [Fact]
    public void AFlowSaysWhatItFollows()
    {
        var flow = new FlowItem { Cards = [new Card { Section = Section.When, Type = CardType.GotItem }, new Card { Section = Section.When, Type = CardType.Friend }] };
        Assert.Equal("your friend list, your bags", FlowCosts.Follows(flow));
    }
}
