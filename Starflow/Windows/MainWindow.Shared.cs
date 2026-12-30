using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace Starflow.Windows;

// Shared flows from the GitHub repo's flows folder: a list of names and descriptions, a preview of the
// one you pick, and Add, which brings it in off like any import.
public sealed partial class MainWindow
{
    private string sharedPick = string.Empty;
    private string sharedMessage = string.Empty;
    private string sharedSearch = string.Empty;
    private bool sharedMine;

    private void OpenShared()
    {
        side = Side.Shared;
        selectedCard = null;
        sharedMessage = string.Empty;
        SharedFlows.Refresh(false);
    }

    // Adds copies of a listing's flows, switched off.
    private static List<FlowItem> Bring(Configuration cfg, SharedIndex.Entry entry, List<FlowItem> flows, string folder = "")
    {
        if (!Share.TryRead(Share.All(flows), out var copies, out _)) return [];
        FlowSwitch.Renew(copies);
        foreach (var flow in copies)
        {
            flow.Enabled = false;
            if (folder.Length > 0 && flow.FolderKey.Length == 0) flow.Folder = folder;
            (flow.SharedFrom, flow.SharedMark) = (entry.File, SharedFlows.MarkOf(entry));
            cfg.Flows.Add(flow);
        }
        SavedLists.Arrive(cfg.Lists, cfg.Flows);
        return copies;
    }

    private void DrawShared(Configuration cfg)
    {
        ImGui.TextUnformatted("Shared Flows");
        ImGui.SameLine();
        if (ImGui.SmallButton(SharedFlows.Loading ? "Loading..." : "Refresh")) SharedFlows.Refresh(true);
        ImGui.SameLine();
        if (ImGui.SmallButton("Open Folder")) Util.OpenLink(SharedIndex.Page);
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        ImGui.TextDisabled("Added flows come in switched off. To share yours, open a flow and press Publish.");
        ImGui.Separator();

        if (SharedFlows.Error.Length > 0) Ui.Wrapped(Amber, SharedFlows.Error);
        var entries = SharedFlows.Entries;
        if (entries.Count == 0)
        {
            ImGui.TextDisabled(SharedFlows.Loading ? "Loading the list..." : "No shared flows yet.");
            return;
        }

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##sharedSearch", $"Search {entries.Count} flows: busy, tell, music, Moodles...", ref sharedSearch, 40);
        var searching = sharedMine || sharedSearch.Trim().Length > 0;
        ImGui.Checkbox("For Your Plugins", ref sharedMine);
        Ui.Tip("Only flows that use plugins you have on, and that you haven't added yet.");
        var hits = SharedIndex.Search(entries, sharedSearch);
        if (sharedMine) hits = SharedIndex.ForPlugins(hits, Bridges.PluginLoaded, cfg.Flows);
        if (hits.Count == 0) ImGui.TextDisabled("Nothing matches. Try a shorter word.");
        foreach (var group in SharedIndex.Groups)
        {
            var inGroup = hits.FindAll(e => e.Group == group);
            if (inGroup.Count == 0) continue;
            // Closed at first, so the headings show what there is. A search opens them all.
            if (searching) ImGui.TextColored(Ui.Grey, group.ToUpperInvariant());
            else if (!ImGui.CollapsingHeader($"{group} ({inGroup.Count})###shared:{group}")) continue;
            ImGui.Indent();
            foreach (var entry in inGroup) DrawSharedRow(cfg, entry);
            ImGui.Unindent();
        }
    }

    private void DrawSharedRow(Configuration cfg, SharedIndex.Entry entry)
    {
        var picked = entry.File == sharedPick;
        if (ImGui.Selectable($"{entry.Name}##shared:{entry.File}", picked))
        {
            sharedPick = picked ? string.Empty : entry.File;
            sharedMessage = string.Empty;
            if (!picked) SharedFlows.Fetch(entry);
        }
        if (entry.Description.Length > 0) Ui.Wrapped(Ui.Grey, entry.Description);
        if (entry.Flows > 1) ImGui.TextDisabled($"{entry.Flows} flows in a folder");
        var old = cfg.Flows.Find(f => SharedIndex.Newer([entry], f) is not null);
        if (old is not null) ImGui.TextColored(Amber, "You have an older version.");
        if (entry.Needs.Count > 0) ImGui.TextDisabled("Needs: " + string.Join(", ", entry.Needs));
        if (picked) DrawSharedPick(cfg, entry);
        ImGui.Spacing();
    }

    // On a flow you added, when the shared one has changed since.
    private void DrawNewer(Configuration cfg, FlowItem flow, SharedIndex.Entry newer)
    {
        Ui.Wrapped(Amber, "Shared Flows has a newer version of this one.");
        if (ImGui.SmallButton("See It"))
        {
            OpenShared();
            (sharedSearch, sharedPick) = (newer.Name, newer.File);
            SharedFlows.Fetch(newer);
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("Skip This Version")) { flow.SharedMark = newer.Mark; cfg.Save(); }
    }

    private void DrawSharedPick(Configuration cfg, SharedIndex.Entry entry)
    {
        ImGui.Indent();
        var flows = SharedFlows.FlowsIn(entry);
        if (flows is null)
        {
            var error = SharedFlows.ErrorFor(entry);
            if (error.Length > 0)
            {
                Ui.Wrapped(Amber, error);
                if (ImGui.SmallButton("Retry")) SharedFlows.Fetch(entry, true);
                ImGui.SameLine();
            }
            else
            {
                // Picked while another file was downloading: start this one once that finishes.
                SharedFlows.Fetch(entry);
                ImGui.TextDisabled("Loading...");
            }
            if (ImGui.SmallButton("Open on GitHub")) Util.OpenLink(entry.PageUrl);
            ImGui.Unindent();
            return;
        }

        foreach (var flow in flows)
        {
            ImGui.TextUnformatted(flow.Name);
            if (flow.Notes.Trim().Length > 0) Ui.Wrapped(Ui.Grey, flow.Notes.Trim());
            foreach (var section in new[] { Section.When, Section.Do, Section.Until, Section.After })
            {
                var cards = flow.In(section);
                if (cards.Count == 0) continue;
                var join = section == Section.When ? (flow.WhenJoin == Join.All ? " (all)" : " (any)") : string.Empty;
                ImGui.TextDisabled($"{section}{join}: " + string.Join(" · ", cards.Select(c => Catalog.Spelled(c) + (c.Off ? " (off)" : string.Empty))));
            }
            var picks = flow.Cards.Where(c => c.Off && c.Note.Trim().Length > 0).Select(c => c.Note.Trim()).Distinct().ToList();
            if (picks.Count > 0) Ui.Wrapped(Amber, "After adding it: " + string.Join(", ", picks) + ", then switch that card on.");
            if (Catalog.IsReactive(flow) || flow.Cards.Any(c => c.Type == CardType.Chat))
                Ui.Wrapped(Amber, "Reacts to chat, combat, or other players. Check who can set it off first.");
            var touches = flow.Cards.Where(c => c.Type is CardType.PluginSet or CardType.Collection).Select(c => c.Value)
                .Concat(flow.Cards.Where(c => c.Type == CardType.PluginControl).Select(Bridges.ControlPlugin)).Where(v => v.Length > 0).Distinct().ToList();
            if (touches.Count > 0) ImGui.TextDisabled("Touches plugins: " + string.Join(", ", touches));
            // The full name, because a card's own note can say something else.
            var calls = flow.Cards.Where(c => c.Type == CardType.PluginCall && c.Value.Length > 0).Select(c => c.Value).Distinct().ToList();
            if (calls.Count > 0) Ui.Wrapped(Amber, "Calls plugin functions: " + string.Join(", ", calls));
            var needs = flow.Cards.SelectMany(Catalog.PluginsOf).Distinct(StringComparer.OrdinalIgnoreCase).Where(p => !Bridges.PluginLoaded(p)).ToList();
            if (needs.Count > 0) Ui.Wrapped(Amber, "Not installed or off: " + string.Join(", ", needs));
        }

        if (ImGui.Button(flows.Count == 1 ? "Add##shared" : $"Add all {flows.Count}##shared"))
        {
            var last = Bring(cfg, entry, flows).LastOrDefault()?.Id ?? string.Empty;
            cfg.Save();
            sharedMessage = $"Added {flows.Count}. {(flows.Count == 1 ? "It is" : "They are")} off.";
            if (last.Length > 0)
            {
                selectedId = last;
                selectedCard = null;
            }
        }
        ImGui.SameLine();
        if (flows.Count == 1 && cfg.Flows.Find(f => f.SharedFrom == entry.File && f.SharedMark != SharedFlows.MarkOf(entry)) is { } mine)
        {
            if (ImGui.Button("Update Mine##shared"))
            {
                plugin.Engine.Forget(mine);
                SharedIndex.Update(mine, flows[0], SharedFlows.MarkOf(entry));
                cfg.Save();
                OpenFlow(mine.Id);
                sharedMessage = "Updated. It is off, so you can look it over first.";
            }
            Ui.Tip("Replaces the cards on the one you have, along with anything you filled in. Undo brings the old ones back.");
            ImGui.SameLine();
        }
        if (ImGui.Button("Open on GitHub##shared")) Util.OpenLink(entry.PageUrl);
        if (sharedMessage.Length > 0) ImGui.TextDisabled(sharedMessage);
        ImGui.Unindent();
    }
}
