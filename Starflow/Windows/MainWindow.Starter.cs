using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Get Started: tick what you care about, and the shared flows for it are added in one go.
public sealed partial class MainWindow
{
    private readonly HashSet<string> starterTopics = new(StringComparer.OrdinalIgnoreCase);
    // Flows taken out of a ticked topic.
    private readonly HashSet<string> starterSkip = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> starterAdded = [];
    private Task<(List<(SharedIndex.Entry Entry, List<FlowItem> Flows)> Got, int Failed)>? starterTask;
    private string starterMessage = string.Empty;

    private void OpenStarter()
    {
        side = Side.Starter;
        selectedCard = null;
        starterMessage = string.Empty;
        starterAdded.Clear();
        SharedFlows.Refresh(false);
    }

    private void DrawStarter(Configuration cfg)
    {
        TakeStarter(cfg);
        ImGui.TextColored(Teal, "Get Started");
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        if (starterAdded.Count > 0)
        {
            DrawStarterAdded(cfg);
            return;
        }
        ImGui.TextWrapped("Tick what you care about. Starflow adds flows for it, switched off, so you can look them over first.");
        ImGui.Separator();
        if (SharedFlows.Error.Length > 0)
        {
            Ui.Wrapped(Amber, SharedFlows.Error);
            if (ImGui.SmallButton("Retry")) SharedFlows.Refresh(true);
        }
        var entries = SharedFlows.Entries;
        if (entries.Count == 0)
        {
            ImGui.TextDisabled(SharedFlows.Loading ? "Loading the list..." : "The list isn't here yet.");
            return;
        }

        var picked = new List<SharedIndex.Entry>();
        foreach (var (topic, about) in SharedIndex.Topics)
        {
            var inside = SharedIndex.InTopic(entries, topic);
            if (inside.Count == 0) continue;
            var on = starterTopics.Contains(topic);
            if (ImGui.Checkbox($"{topic}##topic", ref on)) { if (on) starterTopics.Add(topic); else starterTopics.Remove(topic); }
            ImGui.Indent();
            Ui.Wrapped(Ui.Grey, about);
            if (on)
            {
                foreach (var entry in inside)
                {
                    if (cfg.Flows.Exists(f => f.SharedFrom == entry.File)) { ImGui.TextDisabled($"{entry.Name}: you have it"); continue; }
                    var off = entry.Needs.Where(n => !Bridges.PluginLoaded(n)).ToList();
                    var take = !starterSkip.Contains(entry.File);
                    if (ImGui.Checkbox($"{entry.Name}##take{entry.File}", ref take)) { if (take) starterSkip.Remove(entry.File); else starterSkip.Add(entry.File); }
                    Ui.Tip(entry.Description);
                    if (off.Count > 0) { ImGui.SameLine(); ImGui.TextColored(Amber, "needs " + string.Join(", ", off)); }
                    if (take) picked.Add(entry);
                }
            }
            ImGui.Unindent();
        }

        ImGui.Spacing();
        var ready = picked.Count > 0 && starterTask is null;
        if (!ready) ImGui.BeginDisabled();
        if (ImGui.Button(starterTask is not null ? "Adding...###starter" : picked.Count == 0 ? "Add Flows###starter" : $"Add {picked.Count} Flow{(picked.Count == 1 ? string.Empty : "s")}###starter"))
        {
            starterMessage = string.Empty;
            starterTask = Task.Run(() => SharedFlows.Gather(picked));
        }
        if (!ready) ImGui.EndDisabled();
        if (starterMessage.Length > 0) Ui.Wrapped(Amber, starterMessage);
    }

    // The download runs on its own. What it brought is added here, between frames.
    private void TakeStarter(Configuration cfg)
    {
        if (starterTask is not { IsCompleted: true } done) return;
        starterTask = null;
        if (!done.IsCompletedSuccessfully)
        {
            starterMessage = "Could not load them. Try again in a moment.";
            return;
        }
        var (got, failed) = done.Result;
        foreach (var (entry, flows) in got) starterAdded.AddRange(Bring(cfg, entry, flows, entry.Topic).Select(f => f.Id));
        if (got.Count > 0) cfg.Save();
        starterMessage = failed == 0 ? string.Empty : $"{failed} could not be loaded. Try those again in a moment.";
    }

    private void DrawStarterAdded(Configuration cfg)
    {
        ImGui.TextWrapped($"Added {starterAdded.Count}, each topic in its own folder. Tick the ones you want on, or click a name to look at it.");
        ImGui.Separator();
        foreach (var flow in starterAdded.Select(id => cfg.Flows.Find(f => f.Id == id)).OfType<FlowItem>())
        {
            var gaps = Catalog.Missing(flow);
            var on = flow.Enabled;
            if (gaps.Count > 0) ImGui.BeginDisabled();
            if (ImGui.Checkbox("##on" + flow.Id, ref on)) { flow.Enabled = on; cfg.Save(); }
            if (gaps.Count > 0) ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Selectable($"{flow.Name}##added{flow.Id}", flow.Id == selectedId)) selectedId = flow.Id;
            if (flow.Notes.Trim().Length > 0) Ui.Tip(flow.Notes.Trim());
            var fill = flow.Cards.Where(c => c.Off && c.Note.Trim().Length > 0).Select(c => c.Note.Trim()).Distinct().ToList();
            if (gaps.Count > 0) Ui.Wrapped(Amber, gaps[0]);
            else if (fill.Count > 0) Ui.Wrapped(Amber, "First: " + string.Join(", ", fill) + ", then switch that card on.");
        }
        ImGui.Spacing();
        if (starterMessage.Length > 0) Ui.Wrapped(Amber, starterMessage);
        if (ImGui.Button("Pick More")) starterAdded.Clear();
    }
}
