using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// A folder of flows as one code or one listing, and newer versions of shared flows.
public sealed class BundleTests
{
    private static Card Toast(string text) => new() { Section = Section.Do, Type = CardType.Toast, Value = text };
    private static Card InDuty() => new() { Section = Section.When, Type = CardType.State, Value = "InDuty" };

    private static List<FlowItem> Raid()
    {
        var quiet = new FlowItem { Name = "Quiet", Folder = "Mine/Raid Night/Sound", Notes = "for Ann Ash", Cards = [InDuty(), Toast("Hush")] };
        var start = new FlowItem
        {
            Name = "Start", Folder = "Mine/Raid Night", SharedFrom = "x.txt",
            Cards = [InDuty(), new Card { Type = CardType.FlowSet, Section = Section.Do, Value = quiet.Id }, new Card { Type = CardType.FlowSet, Section = Section.Do, Value = "folder:Mine/Raid Night/Sound" }],
        };
        return [quiet, start, new FlowItem { Name = "Other", Cards = [InDuty(), Toast("x")] }];
    }

    [Fact]
    public void AFolderBecomesOneCodeAndComesBackWhole()
    {
        var all = Raid();
        var bundle = FlowSwitch.Bundle(all, "mine/raid night");
        Assert.Equal(["raid night/Sound", "raid night"], bundle.Select(f => f.Folder));
        Assert.Equal("Mine/Raid Night/Sound", all[0].Folder);
        Assert.True(Share.TryRead(Share.Code(FlowSwitch.Bundle(all, "Mine/Raid Night"), out _), out var back, out _));
        FlowSwitch.Renew(back);
        Assert.Equal(["Raid Night/Sound", "Raid Night"], back.Select(f => f.Folder));
        Assert.Equal([back[0].Id, "folder:Raid Night/Sound"], back[1].In(Section.Do).Select(c => c.Value));
        Assert.Null(back[1].SharedFrom);
        Assert.NotEqual(all[0].Id, back[0].Id);
    }

    [Fact]
    public void PublishingAFolderKeepsItsCardsPointingInside()
    {
        var draft = PublishForm.MakeFolder(Raid(), "Mine/Raid Night", "Savage Evening", "Quiet and ready.", [], [])!;
        Assert.Equal(2, draft.Flows.Count);
        Assert.Equal(["Savage Evening/Sound", "Savage Evening"], draft.Flows.Select(f => f.Folder));
        Assert.Equal([draft.Flows[0].Id, "folder:Savage Evening/Sound"], draft.Flows[1].In(Section.Do).Select(c => c.Value));
        Assert.All(draft.Flows, f => Assert.Empty(f.Notes));
        // The typed toast was left out, so that flow has nothing to do yet.
        Assert.Equal(["Quiet: Nothing is left for it to do. Tick the text it needs."], PublishForm.Stops(draft, "", []));

        var ticked = PublishForm.MakeFolder(Raid(), "Mine/Raid Night", "Savage Evening", "Quiet and ready.", [], Raid().SelectMany(f => f.Cards).Select(c => c.Id).ToList())!;
        Assert.Single(ticked.Typed);
    }

    [Fact]
    public void PublishingAFolderHoldsBackNamesAndOutsideFlows()
    {
        var all = Raid();
        all[0].Name = "Ann Ash's Set";
        all[1].Cards.Add(new Card { Type = CardType.FlowSet, Section = Section.Do, Value = all[2].Id });
        var draft = PublishForm.MakeFolder(all, "Mine/Raid Night", "Savage Evening", "Quiet and ready.", ["Ann Ash@Gilgamesh"], [all[0].Cards[1].Id])!;
        Assert.Contains(PublishForm.Stops(draft, "", ["Ann Ash@Gilgamesh"]), s => s.Contains("rename it first"));
        Assert.Single(draft.LeftOut);
        Assert.True(draft.Flows[1].Cards[^1].Off);
        // One flow on its own takes nothing along that points elsewhere.
        var alone = PublishForm.Make(all[1], "Start", "Starts it.", [], [])!;
        Assert.Equal(3, alone.LeftOut.Count);
    }

    [Fact]
    public void ANewerSharedFlowIsNoticedAndTakesTheOldOnesPlace()
    {
        var entry = new SharedIndex.Entry { File = "wave.txt", Mark = "new" };
        var mine = new FlowItem { Name = "Wave", Folder = "Fun", Priority = 4, Enabled = true, SharedFrom = "wave.txt", SharedMark = "old", Cards = [InDuty()] };
        Assert.Same(entry, SharedIndex.Newer([entry], mine));
        Assert.Null(SharedIndex.Newer([entry], new FlowItem { Name = "Wave" }));
        Assert.Null(SharedIndex.Newer([new() { File = "wave.txt" }], mine));

        var id = mine.Id;
        var newer = new FlowItem { Name = "Wave Back", CooldownSec = 9, Cards = [InDuty(), Toast("hi")] };
        SharedIndex.Update(mine, newer, "new");
        Assert.Null(SharedIndex.Newer([entry], mine));
        Assert.Equal((id, "Wave Back", "Fun", 4, false, 9f, 2), (mine.Id, mine.Name, mine.Folder, mine.Priority, mine.Enabled, mine.CooldownSec, mine.Cards.Count));
        Assert.DoesNotContain(newer.Cards[1], mine.Cards);
    }
}
