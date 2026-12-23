using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// The activity log, deleted flows, backups, and the one on and off switch.
public class KeepingTests
{
    private static readonly DateTime At = new(2026, 12, 23, 18, 45, 2);

    [Fact]
    public void LogCountsRepeatsAndFindsNewestFirst()
    {
        var log = new ActivityLog();
        log.Add(At, "a", "Duty", Did.Started, "In Duty");
        log.Add(At, "a", "Duty", Did.Failed, "Glamour: no\ndesign");
        log.Add(At, "a", "Duty", Did.Failed, "Glamour: no\ndesign");
        log.Add(At, "b", "Town", Did.Started, "Place Town");
        Assert.Equal(3, log.Lines.Count);
        Assert.Equal("18:45:02  Duty: Failed · Glamour: no design  ×2", log.Lines[1].Line);
        Assert.Equal(["Town", "Duty"], log.Find("started").Select(l => l.Flow));
        Assert.Equal(2, log.Find(null, "a").Count());
        Assert.Empty(log.Find("nothing like it"));
    }

    [Fact]
    public void LogDropsTheOldest()
    {
        var log = new ActivityLog();
        for (var i = 0; i < ActivityLog.Max + 25; i++) log.Add(At, "a", "F", Did.Ran, "card " + i);
        Assert.Equal(ActivityLog.Max, log.Lines.Count);
        Assert.Equal("card 25", log.Lines[0].Detail);
        log.Add(At, "a", "F", Did.Ran, new string('x', 900));
        Assert.True(log.Lines[^1].Detail.Length < 260);
    }

    [Fact]
    public void DeletedFlowComesBackOff()
    {
        var flow = new FlowItem { Name = "Gone", Enabled = true };
        var trash = new List<DeletedFlow>();
        var flows = new List<FlowItem>();
        Trash.Put(trash, flow, At);
        Assert.Same(flow, Trash.Restore(trash, flows, trash[0]));
        Assert.Empty(trash);
        Assert.False(Assert.Single(flows).Enabled);

        // One with the same ID is already there.
        var twin = new FlowItem { Id = flow.Id, Name = "Twin" };
        Trash.Put(trash, twin, At);
        Trash.Restore(trash, flows, trash[0]);
        Assert.Equal(2, flows.Select(f => f.Id).Distinct().Count());
        for (var i = 0; i < Trash.Max + 5; i++) Trash.Put(trash, new FlowItem { Name = "F" + i }, At);
        Assert.Equal(Trash.Max, trash.Count);
        Assert.Equal("F" + (Trash.Max + 4), trash[0].Flow.Name);
    }

    [Fact]
    public void BackupsKeepTheNewestAndLeaveOtherFilesAlone()
    {
        Assert.Equal("flows-2026-12-23.json", BackupNames.Daily(At));
        Assert.True(BackupNames.TryRead(BackupNames.Extra(At), out var read, out var daily));
        Assert.Equal((At, false), (read, daily));
        Assert.False(BackupNames.TryRead("flows-notes.json", out _, out _));

        var names = Enumerable.Range(0, 20).Select(i => BackupNames.Daily(At.AddDays(-i))).ToList();
        names.AddRange(Enumerable.Range(0, 12).Select(i => BackupNames.Extra(At.AddMinutes(-i))));
        names.Add("my own copy.json");
        var old = BackupNames.Old(names);
        Assert.Equal(20 - BackupNames.KeepDaily + 12 - BackupNames.KeepExtra, old.Count);
        Assert.DoesNotContain("my own copy.json", old);
        Assert.DoesNotContain(BackupNames.Daily(At), old);
        Assert.Contains(BackupNames.Daily(At.AddDays(-19)), old);
    }

    [Fact]
    public void OldOffModeBecomesUntickedPrompt()
    {
        var flow = new FlowItem { Enabled = true, Mode = RunMode.Off }.Settle();
        Assert.Equal((false, RunMode.Ask), (flow.Enabled, flow.Mode));
        Assert.True(Share.TryRead("""{ "Name": "Old", "Mode": "Off", "Enabled": true }""", out var flows, out _));
        Assert.Equal((false, RunMode.Ask), (flows[0].Enabled, flows[0].Mode));
        Assert.Equal((true, RunMode.Auto), new FlowItem { Mode = RunMode.Auto }.Settle() is var f ? (f.Enabled, f.Mode) : default);
    }

    [Fact]
    public void BecauseNamesTheCardsBehindIt()
    {
        var flow = new FlowItem { WhenJoin = Join.All };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "InDuty" });
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Role, Value = "Healer" });
        var world = new World { Role = "Healer" };
        Assert.Equal("In Duty", Eval.Because(flow, Section.When, world, false));
        Assert.Equal("Role Healer", Eval.Because(flow, Section.When, world, true));
    }

    [Fact]
    public void EveryCardHasWhatItNeeds()
    {
        Assert.Equal(CardTable.All.Count, CardTable.All.Select(c => c.Type).Distinct().Count());
        foreach (var info in CardTable.All)
        {
            Assert.True(info.Chip is not null, info.Type + " has no words for its card");
            Assert.Equal(info.Condition, info.Match is not null);
            var card = Catalog.Make(info.Condition ? Section.When : Section.Do, info.Type);
            Assert.False(string.IsNullOrWhiteSpace(card.Label), info.Type);
            Assert.True(char.IsUpper(info.Label[0]) && char.IsUpper(card.Label[0]) || !char.IsLetter(card.Label[0]), card.Label);
            // An empty snapshot does not throw, on any card.
            if (info.Condition) Eval.CardMatches(card, new World());
        }
    }
}
