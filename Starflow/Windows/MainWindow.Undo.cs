using System;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The Undo and Redo buttons, and when a change counts as one step.
public sealed partial class MainWindow
{
    private readonly UndoHistory history = new();
    private int seenRevision = -1;
    private uint lastActive;

    // Typing in a box or dragging a slider saves many times. It becomes one step when you let go of it.
    private void NoteChanges(Configuration cfg)
    {
        var active = ImGuiP.GetActiveID();
        var busy = active != 0 && (lastActive == 0 || lastActive == active);
        lastActive = active;
        if (cfg.Revision == seenRevision || (busy && seenRevision >= 0)) return;
        if (SavedLists.Tidy(cfg.Lists, cfg.Flows)) cfg.Save();
        seenRevision = cfg.Revision;
        history.Note(cfg.Flows, cfg.Folders, cfg.Lists);
    }

    private void DrawUndo(Configuration cfg)
    {
        StepButton(cfg, "Undo", history.NextUndo, false);
        ImGui.SameLine(0, 2);
        StepButton(cfg, "Redo", history.NextRedo, true);
    }

    private void StepButton(Configuration cfg, string label, UndoHistory.Step? step, bool forward)
    {
        if (step is null) ImGui.BeginDisabled();
        var clicked = ImGui.Button(label);
        if (step is null) ImGui.EndDisabled();
        else Ui.Tip($"{label}: {step.What}\nTurning a flow on or off isn't undone.");
        if (!clicked) return;

        var done = forward ? history.Redo(cfg.Flows, cfg.Folders, Gone, Back, cfg.Lists) : history.Undo(cfg.Flows, cfg.Folders, Gone, Back, cfg.Lists);
        if (done is null) return;
        cfg.Save();
        seenRevision = cfg.Revision;
        // Go to where it happened, so you can see it.
        if (cfg.Flows.Find(f => f.Id == done.FlowId) is { } flow)
        {
            selectedId = flow.Id;
            side = Side.Card;
            selectedCard = flow.Cards.Find(c => c.Id == done.CardId)?.Id ?? flow.Cards.Find(c => c.Id == selectedCard)?.Id;
        }
        else if (selectedId is not null && !cfg.Flows.Exists(f => f.Id == selectedId))
        {
            selectedId = null;
            selectedCard = null;
        }

        void Gone(FlowItem flow)
        {
            plugin.Engine.Forget(flow);
            // Redoing a delete puts it back under Activity, Deleted.
            if (forward) Trash.Put(cfg.Deleted, flow, DateTime.Now);
        }

        void Back(FlowItem flow) => cfg.Deleted.RemoveAll(d => d.Flow.Id == flow.Id);
    }
}
