using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// Saved values, Moodles, and the savestate that puts them back.
public class SavedTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 20, 0, 0, DateTimeKind.Utc);
    private const string Me = "Wind-up Me@Siren";

    private static World Of(List<SavedValue> saved, IReadOnlyList<MoodleInfo>? moodles = null) => new()
    {
        LoggedIn = true, CharacterName = "Wind-up Me", HomeWorldName = "Siren", JobAbbr = "WHM", Saved = saved, MoodleSource = () => moodles,
    };

    [Fact]
    public void AValueIsKeptPerCharacterAndFallsBackToTheSharedOne()
    {
        var list = new List<SavedValue>();
        Assert.True(SavedValues.Set(list, "Battery Level", "80%", Me, "Flow", Now));
        Assert.False(SavedValues.Set(list, "battery_level", "80%", Me, "Flow", Now));
        SavedValues.Set(list, "battery level", "full", string.Empty, "Flow", Now);
        Assert.Equal("80%", SavedValues.Find(list, "Battery Level", Me)!.Value);
        Assert.Equal("full", SavedValues.Find(list, "Battery Level", "Someone Else@Siren")!.Value);
        Assert.Equal("At 80% now", Tokens.Fill("At {v:Battery Level} now", Of(list)));
        Assert.Equal("{\"a\":\"80%\"}", Tokens.Fill("{\"a\":\"{v:battery_level}\"}", Of(list)));
        Assert.Equal("[]", Tokens.Fill("[{v:nothing}]", Of(list)));
        Assert.True(SavedValues.Clear(list, "battery level", Me));
        Assert.Equal("full", Of(list).SavedText("battery level"));
    }

    [Fact]
    public void NamesAreSafeInATokenAndLinesAreFlattened()
    {
        Assert.Equal("my_value", SavedValues.Clean("  My  Value! "));
        Assert.Equal("{v:pf_text}", SavedValues.Token("PF text"));
        Assert.True(SavedValues.Clean(new string('a', 99)).Length <= SavedValues.NameMax);
        var list = new List<SavedValue>();
        SavedValues.Set(list, "x", "one\r\ntwo", Me, string.Empty, Now);
        Assert.Equal("one two", list[0].Value);
        Assert.False(SavedValues.Set(list, "!!", "x", Me, string.Empty, Now));
    }

    [Theory]
    [InlineData("", "", "1")]
    [InlineData("4", "2", "6")]
    [InlineData("4", "-1", "3")]
    [InlineData("a word", "5", "5")]
    [InlineData("1.5", "1", "2.5")]
    public void AddCounts(string have, string add, string sum)
    {
        Assert.True(SavedValues.Add(have, add, out var got));
        Assert.Equal(sum, got);
        Assert.False(SavedValues.Add(have, "lots", out _));
    }

    [Fact]
    public void SavedValueCardCompares()
    {
        var list = new List<SavedValue>();
        SavedValues.Set(list, "visits", "12", Me, string.Empty, Now);
        SavedValues.Set(list, "job", "WHM", Me, string.Empty, Now);
        bool Is(string name, string value, bool not = false) =>
            Eval.CardMatches(new Card { Section = Section.When, Type = CardType.Saved, Option = name, Value = value, Not = not }, Of(list));
        Assert.True(Is("visits", ""));
        Assert.True(Is("visits", ">=10"));
        Assert.False(Is("visits", "<10"));
        Assert.True(Is("job", "={job}"));
        Assert.False(Is("other", ""));
        Assert.True(Is("other", "", not: true));
    }

    [Fact]
    public void ASavedValueCannotCarryAReactionIntoACombatAction()
    {
        var flow = new FlowItem { Name = "x" };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Saved, Option = "low" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Command, Value = "/ac Cure <me>" });
        Assert.NotEmpty(Catalog.Missing(flow));
    }

    private static readonly MoodleInfo[] All =
    [
        new("11111111-0000-0000-0000-000000000001", "Battery", "Battery/80%"),
        new("11111111-0000-0000-0000-000000000002", "Battery", "Battery/40%"),
        new("11111111-0000-0000-0000-000000000003", "Sleepy", "Mood/Sleepy"),
    ];

    [Fact]
    public void MoodlesAreFoundByIdPathOrAClearTitle()
    {
        Assert.Equal(All[1], Moodles.Find(All, null, "battery/40%"));
        Assert.Equal(All[2], Moodles.Find(All, "", "Sleepy"));
        Assert.Null(Moodles.Find(All, null, "Battery"));
        Assert.Equal(All[0], Moodles.Find(All, All[0].Id, "an old name"));
        Assert.Equal("Low Power", Moodles.Plain("[color=5][glow=1]Low Power[/glow][/color]"));
        Assert.Equal("Battery", All[0].Folder);
        var group = Moodles.Pack([(All[0].Id, "Battery/80%"), (All[0].Id, "again"), (All[1].Id, "Battery/40%")]);
        Assert.Equal(2, Moodles.Group(group).Count);
        Assert.Equal("Battery/40%", Moodles.Group(group)[1].Name);
    }

    [Fact]
    public void MoodleCardsKnowTheirSlotAndTheirPlugin()
    {
        var on = new Card { Section = Section.Do, Type = CardType.Moodle, Option = Moodles.PutOn, Value = All[0].Path, Extra = All[0].Id, Flag = false };
        Assert.Equal("moodle:" + All[0].Id, Moodles.Slot(on, on.Extra, on.Value));
        on.Flag = true;
        Assert.Equal("moodle:in Battery", Moodles.Slot(on, on.Extra, on.Value));
        on.Option = Moodles.ClearAll;
        Assert.Null(Moodles.Slot(on, on.Extra, on.Value));
        on.Back = true;
        Assert.Equal(Moodles.All, Moodles.Slot(on, on.Extra, on.Value));

        var when = new Card { Section = Section.When, Type = CardType.MoodleOn, Value = "Battery" };
        Assert.True(Eval.CardMatches(when, Of([], [All[0]])));
        Assert.False(Eval.CardMatches(when, Of([], [All[2]])));
        when.Not = true;
        Assert.True(Eval.CardMatches(when, Of([], [All[2]])));
        // Moodles is off: neither a yes nor a no.
        Assert.False(Eval.CardMatches(when, Of([])));
    }

    // ---------- savestate ----------

    private static readonly string[] Eighty = ["80"], Forty = ["40"], None = [];

    [Fact]
    public void ChangesInPlayAreRememberedOnceTheySettle()
    {
        var keep = new MoodleKeep();
        Assert.Equal(MoodleKeep.Next.Save, keep.Step(Eighty, null, null, Now, true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(Eighty, Eighty, null, Now.AddSeconds(1), true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(Forty, Eighty, null, Now.AddSeconds(2), true));
        Assert.Equal(MoodleKeep.Next.Save, keep.Step(Forty, Eighty, null, Now.AddSeconds(6), true));
        // Taking it off yourself counts too.
        keep.Step(None, Forty, null, Now.AddSeconds(7), true);
        Assert.Equal(MoodleKeep.Next.Save, keep.Step(None, Forty, null, Now.AddSeconds(11), true));
    }

    [Fact]
    public void WhatAZoneChangeLosesGoesBackOn()
    {
        var keep = new MoodleKeep();
        keep.Step(Eighty, Eighty, null, Now, true);
        // Gone a moment before the loading screen: too short to count as yours.
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(None, Eighty, null, Now.AddSeconds(1), true));
        var arrived = Now.AddSeconds(20);
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(None, Eighty, arrived, arrived, true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(None, Eighty, arrived, arrived.AddSeconds(5), true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(None, Eighty, arrived, arrived.AddSeconds(7), false));
        Assert.Equal(MoodleKeep.Next.Restore, keep.Step(None, Eighty, arrived, arrived.AddSeconds(8), true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(Eighty, Eighty, arrived, arrived.AddSeconds(9), true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(Eighty, Eighty, arrived, arrived.AddSeconds(60), true));
    }

    [Fact]
    public void LoggingInBringsBackTheLastOneNotTheOneMoodlesRemembers()
    {
        var keep = new MoodleKeep();
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(Eighty, Forty, Now, Now.AddSeconds(1), true));
        Assert.Equal(MoodleKeep.Next.Restore, keep.Step(Eighty, Forty, Now, Now.AddSeconds(7), true));
        // Switched on in the middle of play, what is on counts.
        Assert.Equal(MoodleKeep.Next.Save, new MoodleKeep().Step(Eighty, Forty, Now, Now.AddMinutes(20), true));
    }

    [Fact]
    public void ItStopsTryingWithoutForgetting()
    {
        var keep = new MoodleKeep();
        var steps = Enumerable.Range(0, 120).Select(s => keep.Step(None, Forty, Now, Now.AddSeconds(s), true)).Where(n => n != MoodleKeep.Next.Nothing).ToList();
        Assert.Equal([MoodleKeep.Next.Restore, MoodleKeep.Next.Restore, MoodleKeep.Next.Restore, MoodleKeep.Next.GaveUp], steps);
    }

    [Fact]
    public void MoodlesReloadingIsNotAChange()
    {
        var keep = new MoodleKeep();
        keep.Step(Eighty, Eighty, null, Now, true);
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(null, Eighty, null, Now.AddSeconds(5), true));
        Assert.Equal(MoodleKeep.Next.Nothing, keep.Step(None, Eighty, null, Now.AddSeconds(6), true));
        Assert.Equal(MoodleKeep.Next.Restore, keep.Step(None, Eighty, null, Now.AddSeconds(12), true));
    }

    [Fact]
    public void YourMoodlesStayOutOfWhatYouPublish()
    {
        var flow = new FlowItem { Name = "Battery" };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "LoggedIn" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.MoodleKeep, Value = "battery", Extra = $"{All[0].Id}|My Private Moodle" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Moodle, Option = Moodles.PutOn, Value = "{v:battery}" });
        var draft = PublishForm.Make(flow, "Battery", "Keeps it", [], [])!;
        Assert.DoesNotContain("Private", Share.One(draft.Flow));
        Assert.DoesNotContain(All[0].Id, Share.One(draft.Flow));
        Assert.False(draft.Flow.Cards.Single(c => c.Type == CardType.Moodle).Off);
    }
}
