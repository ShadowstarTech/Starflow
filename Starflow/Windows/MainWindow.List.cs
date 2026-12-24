using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The left side: every flow, in folders.
public sealed partial class MainWindow
{
    private void DrawList(Configuration cfg)
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Filter by name or notes", ref filter, 80);
        ImGui.SetNextItemWidth(-64);
        ImGui.InputTextWithHint("##new", "New flow", ref newName, 80);
        ImGui.SameLine();
        if (ImGui.Button("Add") && !string.IsNullOrWhiteSpace(newName))
        {
            var flow = new FlowItem { Name = newName.Trim(), Enabled = false, Mode = RunMode.Auto, Folder = CurrentFolder(cfg) };
            newName = string.Empty;
            Add(cfg, flow);
        }

        if (ImGui.Button("Templates")) ImGui.OpenPopup("templates");
        if (ImGui.BeginPopup("templates"))
        {
            ImGui.TextDisabled("Templates open off. Fill the blank fields to turn them on.");
            if (ImGui.Selectable("Character Select: Plugins Only There")) Add(cfg, Catalog.LoggedOutTemplate());
            if (ImGui.Selectable("Duty: Swap Plugin Collections")) Add(cfg, Catalog.DutyTemplate());
            if (ImGui.Selectable("Housing: At a Plot")) Add(cfg, Catalog.HousingTemplate());
            if (ImGui.Selectable("Schedule: Weekday Evenings")) Add(cfg, Catalog.ScheduleTemplate());
            if (ImGui.Selectable("Town: Search Comment in Town")) Add(cfg, Catalog.TownTemplate());
            ImGui.Separator();
            if (ImGui.Selectable("Shared Flows from GitHub...")) OpenShared();
            Tip("Ready-made flows from other players.");
            ImGui.EndPopup();
        }
        NextButton("Import");
        if (ImGui.Button("Import"))
        {
            side = Side.Import;
            selectedCard = null;
        }
        Next(110);
        var sort = cfg.ListSort;
        string[] sorts = ["By Priority", "By Name"];
        ImGui.SetNextItemWidth(-1);
        if (Ui.Combo("##sort", ref sort, sorts, sorts.Length)) { cfg.ListSort = sort; cfg.Save(); }

        ImGui.SetNextItemWidth(-64);
        ImGui.InputTextWithHint("##folder", "New folder (a/b nests)", ref newFolder, 80);
        ImGui.SameLine();
        if (ImGui.Button("Folder") && Folders.Clean(newFolder).Length > 0)
        {
            AddFolder(cfg, Folders.Clean(newFolder));
            newFolder = string.Empty;
        }

        ImGui.Separator();
        ImGui.BeginChild("tree", Vector2.Zero, false);
        ImGui.Selectable("All Flows (Top Level)##root", false);
        Tip("Drag a flow or folder onto a folder to move it there, or here for the top level.\nRight-click a folder to rename it, add one inside, or remove it.");
        DropTarget(cfg, string.Empty);
        DrawFolder(cfg, string.Empty, AllFolders(cfg));
        ImGui.EndChild();
    }

    private void DrawFolder(Configuration cfg, string path, List<string> all)
    {
        foreach (var child in all.Where(f => Folders.Parent(f).Equals(path, StringComparison.OrdinalIgnoreCase)))
        {
            var count = cfg.Flows.Count(f => Folders.Under(f.FolderKey, child));
            var on = cfg.Flows.Count(f => Folders.Under(f.FolderKey, child) && plugin.Engine.IsActive(f.Id));
            var label = on > 0 ? $"{Folders.Leaf(child)}  ({on} on / {count})" : $"{Folders.Leaf(child)}  ({count})";
            var open = ImGui.TreeNodeEx("folder:" + child, ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth, label);
            if (ImGui.BeginDragDropSource())
            {
                dragFolder = child;
                dragId = null;
                ImGui.SetDragDropPayload(DragFolder, ReadOnlySpan<byte>.Empty, ImGuiCond.None);
                ImGui.TextUnformatted("Folder " + Folders.Leaf(child));
                ImGui.EndDragDropSource();
            }
            DropTarget(cfg, child);
            FolderMenu(cfg, child);
            if (!open) continue;
            DrawFolder(cfg, child, all);
            ImGui.TreePop();
        }

        var flows = cfg.Flows.Where(f => f.FolderKey.Equals(path, StringComparison.OrdinalIgnoreCase));
        flows = cfg.ListSort == 1
            ? flows.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            : flows.OrderByDescending(f => f.Priority).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var flow in flows.ToList()) FlowRow(flow);
    }

    private void FolderMenu(Configuration cfg, string folder)
    {
        if (!ImGui.BeginPopupContextItem("ctx:" + folder, ImGuiPopupFlags.MouseButtonRight)) return;
        if (menuFolder != folder)
        {
            menuFolder = folder;
            renameText = Folders.Leaf(folder);
            subfolderText = string.Empty;
        }
        ImGui.TextDisabled(folder);
        ImGui.SetNextItemWidth(180);
        ImGui.InputTextWithHint("##rename", "Folder name", ref renameText, 60);
        ImGui.SameLine();
        if (ImGui.Button("Rename") && Folders.Clean(renameText).Length > 0 && !renameText.Contains('/'))
        {
            Repath(cfg, folder, Folders.Clean(Folders.Parent(folder) + "/" + renameText));
            ImGui.CloseCurrentPopup();
        }
        ImGui.SetNextItemWidth(180);
        ImGui.InputTextWithHint("##sub", "Subfolder name", ref subfolderText, 60);
        ImGui.SameLine();
        if (ImGui.Button("Add Subfolder") && Folders.Clean(subfolderText).Length > 0)
        {
            AddFolder(cfg, Folders.Clean(folder + "/" + subfolderText));
            ImGui.CloseCurrentPopup();
        }
        if (Folders.Parent(folder).Length > 0 && ImGui.Selectable("Move to Top Level"))
            Repath(cfg, folder, Folders.Leaf(folder));
        ImGui.Separator();
        if (ImGui.Selectable("Remove Folder (Flows Move Up a Level)"))
        {
            var parent = Folders.Parent(folder);
            foreach (var flow in cfg.Flows.Where(f => Folders.Under(f.FolderKey, folder)))
                flow.Folder = Folders.Clean(parent + "/" + flow.FolderKey[folder.Length..]);
            var kept = cfg.Folders.Where(f => Folders.Under(f, folder) && !Folders.Clean(f).Equals(folder, StringComparison.OrdinalIgnoreCase))
                .Select(f => Folders.Clean(parent + "/" + Folders.Clean(f)[folder.Length..])).ToList();
            cfg.Folders.RemoveAll(f => Folders.Under(f, folder));
            foreach (var f in kept) if (!cfg.Folders.Contains(f, StringComparer.OrdinalIgnoreCase)) cfg.Folders.Add(f);
            cfg.Save();
        }
        ImGui.EndPopup();
    }

    private static void AddFolder(Configuration cfg, string path)
    {
        if (!cfg.Folders.Contains(path, StringComparer.OrdinalIgnoreCase)) cfg.Folders.Add(path);
        cfg.Save();
    }

    // Moves or renames a folder, with everything under it.
    private static void Repath(Configuration cfg, string from, string to)
    {
        from = Folders.Clean(from);
        to = Folders.Clean(to);
        if (to.Length == 0 || from.Equals(to, StringComparison.OrdinalIgnoreCase)) return;
        if (Folders.Under(to, from)) return; // a folder cannot go inside itself
        string Swap(string path) => Folders.Clean(to + "/" + Folders.Clean(path)[from.Length..]);
        foreach (var flow in cfg.Flows.Where(f => Folders.Under(f.FolderKey, from))) flow.Folder = Swap(flow.FolderKey);
        var moved = cfg.Folders.Where(f => Folders.Under(f, from)).Select(Swap).ToList();
        cfg.Folders.RemoveAll(f => Folders.Under(f, from));
        moved.Add(to);
        foreach (var f in moved) if (!cfg.Folders.Contains(f, StringComparer.OrdinalIgnoreCase)) cfg.Folders.Add(f);
        cfg.Save();
    }

    private void FlowRow(FlowItem flow)
    {
        if (filter.Length > 0 && !flow.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            && !flow.Notes.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
        var engine = plugin.Engine;
        var on = engine.IsActive(flow.Id);
        var asking = engine.Pending.Contains(flow.Id);
        Ui.Dot(on || asking, on ? Green : asking ? Amber : Ui.Grey);
        ImGui.SameLine();

        var tail = !flow.Enabled ? "  · off"
            : on ? "  · on"
            : asking ? "  · prompt"
            : engine.IsHeld(flow.Id) ? "  · held"
            : string.Empty;
        var priority = flow.Priority != 0 ? $"  [{flow.Priority}]" : string.Empty;
        if (on) ImGui.PushStyleColor(ImGuiCol.Text, Teal);
        if (ImGui.Selectable($"{flow.Name}{priority}{tail}##{flow.Id}", flow.Id == selectedId))
        {
            selectedId = flow.Id;
            copyMessage = string.Empty;
            selectedCard = null;
            side = Side.Card;
        }
        if (on) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered() && !ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24);
            ImGui.TextUnformatted(flow.Name);
            ImGui.TextDisabled($"{ModeName(flow.Mode)} · {(flow.OnStop == StopMode.Revert ? "Revert" : "Keep")} · priority {flow.Priority}");
            if (!string.IsNullOrWhiteSpace(flow.Notes)) ImGui.TextUnformatted(flow.Notes);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }

        if (ImGui.BeginDragDropSource())
        {
            dragId = flow.Id;
            dragFolder = null;
            ImGui.SetDragDropPayload(DragFlow, ReadOnlySpan<byte>.Empty, ImGuiCond.None);
            ImGui.TextUnformatted(flow.Name);
            ImGui.EndDragDropSource();
        }
    }

    private static string ModeName(RunMode mode) => mode == RunMode.Auto ? "Auto" : "Prompt";

    private void DropTarget(Configuration cfg, string folder)
    {
        if (!ImGui.BeginDragDropTarget()) return;
        var flowPayload = ImGui.AcceptDragDropPayload(DragFlow, ImGuiDragDropFlags.None);
        if (!flowPayload.IsNull && dragId is not null)
        {
            var flow = cfg.Flows.Find(f => f.Id == dragId);
            if (flow is not null)
            {
                flow.Folder = folder;
                cfg.Save();
            }
            dragId = null;
        }
        var folderPayload = ImGui.AcceptDragDropPayload(DragFolder, ImGuiDragDropFlags.None);
        if (!folderPayload.IsNull && dragFolder is not null)
        {
            Repath(cfg, dragFolder, Folders.Clean(folder + "/" + Folders.Leaf(dragFolder)));
            dragFolder = null;
        }
        ImGui.EndDragDropTarget();
    }

    private static List<string> AllFolders(Configuration cfg)
    {
        var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddPath(string path)
        {
            for (var p = Folders.Clean(path); p.Length > 0; p = Folders.Parent(p)) set.Add(p);
        }
        foreach (var f in cfg.Folders) AddPath(f);
        foreach (var flow in cfg.Flows) AddPath(flow.FolderKey);
        return set.ToList();
    }

    private string CurrentFolder(Configuration cfg) => cfg.Flows.Find(f => f.Id == selectedId)?.FolderKey ?? string.Empty;
}
