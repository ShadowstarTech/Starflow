using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

public sealed class UndoAndWindowTests
{
    private readonly UndoHistory history = new();
    private readonly List<FlowItem> flows = [];
    private readonly List<string> folders = [];
    private readonly List<string> gone = [];
    private readonly List<string> back = [];

    private void Note() => history.Note(flows, folders);
    private UndoHistory.Step? Undo() => history.Undo(flows, folders, f => gone.Add(f.Name), f => back.Add(f.Name));
    private UndoHistory.Step? Redo() => history.Redo(flows, folders, f => gone.Add(f.Name), f => back.Add(f.Name));

    private FlowItem Two()
    {
        var flow = new FlowItem { Name = "Test" };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "GPose" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Command, Value = "/pose" });
        flows.Add(flow);
        Note();
        return flow;
    }

    [Fact]
    public void ADeletedCardComesBackInItsPlace()
    {
        var flow = Two();
        Assert.Null(Undo());
        var (first, second) = (flow.Cards[0], flow.Cards[1]);
        flow.Cards.Remove(first);
        Note();
        Assert.Equal("delete GPose in Test", history.NextUndo?.What);

        var step = Undo();
        Assert.Equal((flow.Id, first.Id), (step!.FlowId, step.CardId));
        Assert.Same(flow, flows[0]);
        Assert.Equal([first.Id, second.Id], flow.Cards.Select(c => c.Id));
        // A running flow holds on to its cards, so one that did not change stays the same card.
        Assert.Same(second, flow.Cards[1]);
        Assert.Null(history.NextUndo);

        Redo();
        Assert.Equal([second.Id], flow.Cards.Select(c => c.Id));
        Assert.Null(history.NextRedo);
    }

    [Fact]
    public void ManyStepsGoBackAndForward()
    {
        var flow = Two();
        foreach (var name in new[] { "One", "Two", "Three" }) { flow.Name = name; Note(); }
        Undo();
        Undo();
        Assert.Equal("One", flow.Name);
        Redo();
        Assert.Equal("Two", flow.Name);
        // A new change drops what could still be redone.
        flow.Priority = 5;
        Note();
        Assert.Null(Redo());
        Undo();
        Assert.Equal(("Two", 0), (flow.Name, flow.Priority));
        for (var i = 1; i <= 80; i++) { flow.Priority = i; Note(); }
        var steps = 0;
        while (Undo() is not null) steps++;
        Assert.Equal((UndoHistory.Max, 30), (steps, flow.Priority));
    }

    [Fact]
    public void OnAndOffIsNotAStepAndIsLeftAlone()
    {
        var flow = Two();
        flow.Notes = "changed";
        Note();
        flow.Enabled = false;
        Note();
        Assert.Equal("change Test", history.NextUndo?.What);
        Undo();
        Assert.Equal((string.Empty, false), (flow.Notes, flow.Enabled));
    }

    [Fact]
    public void DeletedAndAddedFlowsAndFolders()
    {
        var flow = Two();
        flow.Enabled = false;
        flows.Insert(0, new FlowItem { Name = "Other" });
        folders.Add("Social");
        Note();
        flows.Remove(flow);
        Note();
        Assert.Equal("delete Test", history.NextUndo?.What);
        Undo();
        Assert.Equal(["Other", "Test"], flows.Select(f => f.Name));
        Assert.False(flows[1].Enabled);
        Assert.Equal(["Test"], back);
        Assert.Empty(gone);
        Undo();
        Assert.Equal(["Test"], flows.Select(f => f.Name));
        Assert.Empty(folders);
        Assert.Equal(["Other"], gone);
        Redo();
        Assert.Equal((2, "Social"), (flows.Count, folders[0]));
    }

    [Fact]
    public void EveryWindowIsListedOnce()
    {
        Assert.Equal(WindowTable.All.Count, WindowTable.All.Select(w => w.Label.ToLowerInvariant()).Distinct().Count());
        var names = WindowTable.All.SelectMany(w => w.Names).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(WindowTable.All, w => Assert.Contains(w.Group, WindowTable.Groups));
        Assert.Contains(WindowTable.Search("pf"), w => w.Label == "Party Finder");
        Assert.Contains(WindowTable.Search("bag"), w => w.Label == "Inventory");
    }

    private static World With(params string[] names) => new()
    {
        LoggedIn = true,
        WindowSource = () => new GameWindows(new(names, StringComparer.OrdinalIgnoreCase), [.. names.Where(n => n[0] != '_' && n != "ChatLog")]),
    };

    [Theory]
    [InlineData("Inventory", true)]
    [InlineData("map", false)]
    [InlineData("Map|Inventory", true)]
    [InlineData("Any Window", true)]
    [InlineData("SomethingNew", true)]
    [InlineData("_PartyList", true)]
    [InlineData("Party Finder", false)]
    public void WindowsMatchByEitherName(string value, bool open)
    {
        var card = new Card { Section = Section.When, Type = CardType.GameWindow, Value = value };
        Assert.Equal(open, Eval.CardMatches(card, With("InventoryLarge", "SomethingNew", "ChatLog", "_PartyList")));
    }

    [Fact]
    public void OpenNowUsesPlayerWords()
    {
        Assert.Equal(["Inventory", "SomethingNew"], WindowTable.OpenNow(With("InventoryLarge", "SomethingNew", "ChatLog", "_PartyList").Windows));
        Assert.False(Eval.CardMatches(new Card { Type = CardType.GameWindow, Value = "Any Window" }, With("ChatLog", "_PartyList")));
        Assert.Equal("Map or Inventory Open", new Card { Type = CardType.GameWindow, Value = "Map|Inventory" }.Label);
        Assert.Equal("window", Catalog.Missing(new Card { Type = CardType.GameWindow }));
    }
}
