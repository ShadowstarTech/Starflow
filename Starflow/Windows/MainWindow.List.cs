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
        ImGui.InputTextWithHint("##filter", "Search flows, notes, or cards", ref filter, 80);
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
            if (ImGui.Selectable("Build It With Me...")) OpenGuide();
            Tip("Answer three questions in plain words, and Starflow makes the flow.");
            if (ImGui.Selectable("Get Started: Pick What You Care About...")) OpenStarter();
            Tip("Tick a few topics and Starflow adds flows for them.");
            if (ImGui.Selectable("New Scene...")) OpenScene();
            Tip("Music, outfit, title, and more in one switch, put back together.");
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
        Tip("Drag a flow or folder onto a folder to move it there, or here for the top level.\nUntick a folder to rest every flow in it.\nRight-click a folder to rename it, add one inside, or remove it.");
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
            var ticked = FlowSwitch.FolderOn(cfg.FoldersOff, child);
            var rests = FlowSwitch.RestsIn(cfg.FoldersOff, child) is not null;
            var label = $"{Folders.Leaf(child)}  ({(on > 0 ? $"{on} on / " : string.Empty)}{count}){(rests ? "  · off" : string.Empty)}";
            // The same small box a card has.
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Vector2.Zero);
            if (ImGui.Checkbox("##on:" + child, ref ticked)) SwitchFolder(cfg, child, ticked);
            ImGui.PopStyleVar();
            Ui.Tip(!ticked ? "This folder is off, so its flows rest. Tick it to switch them back on, the way you left them."
                : rests ? "On, but the folder around it is off." : "Untick to rest every flow in this folder. Their own On ticks stay as they are.");
            ImGui.SameLine(0, 4);
            if (rests) ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
            var open = ImGui.TreeNodeEx("folder:" + child, ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth, label);
            if (rests) ImGui.PopStyleColor();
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
        var ticked = FlowSwitch.FolderOn(cfg.FoldersOff, folder);
        if (ImGui.Selectable(ticked ? "Switch Folder Off" : "Switch Folder On")) SwitchFolder(cfg, folder, !ticked);
        var inside = cfg.Flows.Where(f => Folders.Under(f.FolderKey, folder)).ToList();
        if (inside.Exists(f => !f.Enabled && Catalog.Missing(f).Count == 0) && ImGui.Selectable("Tick On for Every Flow in It"))
        {
            foreach (var flow in inside.Where(f => Catalog.Missing(f).Count == 0)) flow.Enabled = true;
            cfg.Save();
        }
        if (inside.Exists(f => f.Enabled) && ImGui.Selectable("Untick On for Every Flow in It"))
        {
            foreach (var flow in inside) flow.Enabled = false;
            cfg.Save();
        }
        ImGui.Separator();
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
        QuickMenu(cfg, FlowSwitch.ForFolder(folder));
        var one = Scenes.IsOne(cfg.FoldersOne, folder);
        if (ImGui.MenuItem("One Flow at a Time", string.Empty, one))
        {
            if (one) cfg.FoldersOne.RemoveAll(f => Scenes.IsOne([f], folder));
            else cfg.FoldersOne.Add(folder);
            cfg.Save();
        }
        Tip("Switching one flow in this folder on switches the others off.");
        if (Folders.Parent(folder).Length > 0 && ImGui.Selectable("Move to Top Level"))
            Repath(cfg, folder, Folders.Leaf(folder));
        if (cfg.Flows.Exists(f => Folders.Under(f.FolderKey, folder)))
        {
            ImGui.Separator();
            if (ImGui.Selectable("Copy Folder as a Code"))
            {
                var bundle = FlowSwitch.Bundle(cfg.Flows, folder);
                ImGui.SetClipboardText(Share.Code(bundle, out var blanked));
                Plugin.Notify($"Copied {bundle.Count} flow{(bundle.Count == 1 ? string.Empty : "s")} as one code." + (blanked > 0 ? $" {blanked} private link{(blanked == 1 ? " or file was" : "s or files were")} left out." : string.Empty));
            }
            Tip("One line with every flow in this folder. Paste it into Import to bring them all in.");
            if (ImGui.Selectable("Publish Folder...")) OpenPublishFolder(folder);
            Tip("Share these flows with everyone, as one listing. You see what goes out first.");
        }
        ImGui.Separator();
        if (ImGui.Selectable("Remove Folder (Flows Move Up a Level)"))
        {
            FlowSwitch.Remove(cfg.Flows, cfg.Folders, cfg.FoldersOff, folder);
            cfg.FoldersOne.RemoveAll(f => Folders.Under(f, folder));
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
        if (!FlowSwitch.Repath(cfg.Flows, cfg.Folders, cfg.FoldersOff, from, to)) return;
        cfg.FoldersOne = cfg.FoldersOne.ConvertAll(f => Folders.Under(f, from) ? Folders.Clean(Folders.Clean(to) + "/" + Folders.Clean(f)[Folders.Clean(from).Length..]) : f);
        QuickButtons.Repath(cfg.Quick, from, to);
        cfg.Save();
    }

    private static void SwitchFolder(Configuration cfg, string folder, bool on)
    {
        if (FlowSwitch.SetFolder(cfg.FoldersOff, folder, on)) cfg.Save();
    }

    private void FlowRow(FlowItem flow)
    {
        if (filter.Length > 0 && !Catalog.Finds(flow, filter)) return;
        var engine = plugin.Engine;
        var on = engine.IsActive(flow.Id);
        var asking = engine.Pending.Contains(flow.Id);
        Ui.Dot(on || asking, on ? Green : asking ? Amber : Ui.Grey);
        ImGui.SameLine();

        var tail = !flow.Enabled ? "  · off"
            : !engine.IsOn(flow) ? "  · folder off"
            : on ? "  · on"
            : asking ? "  · prompt"
            : engine.IsHeld(flow.Id) ? "  · held"
            : string.Empty;
        if (SharedIndex.Newer(SharedFlows.Entries, flow) is not null) tail += "  · update";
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
        if (ImGui.BeginPopupContextItem("flowmenu" + flow.Id))
        {
            FlowMenu(flow);
            ImGui.EndPopup();
        }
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

    private void FlowMenu(FlowItem flow)
    {
        var cfg = plugin.Configuration;
        var ready = Catalog.Missing(flow).Count == 0;
        if ((ready || flow.Enabled) && ImGui.Selectable(flow.Enabled ? "Switch Off" : "Switch On")) { flow.Enabled = !flow.Enabled; cfg.Save(); }
        if (ready && ImGui.Selectable("Run Once")) plugin.Engine.RunOnce(flow);
        if (ready && ImGui.Selectable("Try It")) plugin.Engine.Try(flow);
        ImGui.Separator();
        QuickMenu(cfg, flow.Id);
        ImGui.Separator();
        if (ImGui.Selectable("Copy Code")) ImGui.SetClipboardText(Share.Code([flow], out _));
        if (ImGui.Selectable("Copy as Text")) ImGui.SetClipboardText(Starflow.Words.Say(flow));
        Ui.Tip("What it does, in plain words, for a chat or a post. It can include names you typed on its cards.");
    }

    // Puts a flow or folder on the Quick Buttons bar, or takes it off.
    private static void QuickMenu(Configuration cfg, string target)
    {
        var have = QuickButtons.Find(cfg.Quick, target)?.Act;
        if (FlowSwitch.FolderOf(target) is not null)
        {
            if (ImGui.MenuItem("Quick Button", string.Empty, have is not null)) Put(QuickButtons.Switch);
            Tip("A button on screen to switch this folder on or off.");
            return;
        }
        if (!ImGui.BeginMenu("Quick Button")) return;
        foreach (var (key, label) in QuickButtons.Acts)
            if (ImGui.MenuItem(label, string.Empty, have == key)) Put(key);
        ImGui.EndMenu();

        void Put(string act)
        {
            QuickButtons.Set(cfg.Quick, target, act);
            if (have is null) cfg.ShowQuick = true;
            cfg.Save();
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

    private static List<string> AllFolders(Configuration cfg) => FlowSwitch.AllFolders(cfg.Flows, cfg.Folders);

    private string CurrentFolder(Configuration cfg) => cfg.Flows.Find(f => f.Id == selectedId)?.FolderKey ?? string.Empty;
}
