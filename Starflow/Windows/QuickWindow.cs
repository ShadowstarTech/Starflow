using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// Quick Buttons: a small bar for the flows, folders, and commands you picked, and lines that show what is going on.
// It stays on screen until you hide it.
public sealed class QuickWindow : Window
{
    private readonly Plugin plugin;
    // Lines are worked out twice a second, not on every frame.
    private readonly Dictionary<QuickButton, string> said = [];
    private long next;
    private QuickButton? editing;
    private QuickButton draft = new();

    public QuickWindow(Plugin plugin) : base("Starflow Quick Buttons###FlowQuick")
    {
        this.plugin = plugin;
        IsOpen = true;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        Position = new Vector2(200, 200);
        PositionCondition = ImGuiCond.FirstUseEver;
    }

    public override bool DrawConditions() => plugin.Configuration.ShowQuick && Plugin.ClientState.IsLoggedIn;

    public override void PreDraw()
    {
        IsOpen = true;
        Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
        if (plugin.Configuration.QuickLocked) Flags |= ImGuiWindowFlags.NoMove;
    }

    public override void Draw()
    {
        var cfg = plugin.Configuration;
        var folders = FlowSwitch.AllFolders(cfg.Flows, cfg.Folders);
        var shown = QuickButtons.Shown(cfg.Quick, folders);
        if (shown.Count == 0)
        {
            ImGui.TextDisabled("Right-click a flow or folder in Starflow to add it here, or right-click this for text and commands.");
            Menu(cfg, null);
            Editor(cfg);
            return;
        }
        Say(shown);
        for (var i = 0; i < shown.Count; i++)
        {
            if (i > 0 && !cfg.QuickStacked) ImGui.SameLine();
            if (QuickButtons.Free(shown[i])) FreeButton(cfg, shown[i], i);
            else Button(cfg, shown[i]);
        }
        Editor(cfg);
    }

    private void Say(List<QuickButton> shown)
    {
        if (Environment.TickCount64 < next) return;
        next = Environment.TickCount64 + 500;
        said.Clear();
        foreach (var line in shown)
        {
            if (line.Act != QuickButtons.Line) continue;
            var text = Tokens.Fill(line.Target, plugin.Engine.Last).Replace('\n', ' ').Trim();
            said[line] = text.Length == 0 ? "-" : text.Length > 120 ? text[..117] + "..." : text;
        }
    }

    // A line of text, or a button that runs a command.
    private void FreeButton(Configuration cfg, QuickButton button, int at)
    {
        ImGui.PushID("free" + at);
        if (button.Act == QuickButtons.Command)
        {
            var command = Tokens.Fill(button.Target, plugin.Engine.Last).Trim();
            if (ImGui.Button(button.Name.Length == 0 ? button.Target : button.Name) && !ChatSender.TrySend(command, out var error)) Plugin.Notify(error);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(button.Target);
        }
        else
        {
            // One item, so a right-click anywhere on it opens the menu.
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted((button.Name.Length == 0 ? string.Empty : button.Name + ": ") + said.GetValueOrDefault(button, "..."));
        }
        Menu(cfg, button);
        ImGui.PopID();
    }

    private void Edit(QuickButton? button, string act)
    {
        editing = button ?? new QuickButton { Act = act };
        draft = new QuickButton { Act = editing.Act, Name = editing.Name, Target = editing.Target };
    }

    // For a line or a command: its name and what it shows or runs.
    private void Editor(Configuration cfg)
    {
        if (editing is null) return;
        var line = draft.Act == QuickButtons.Line;
        ImGui.Separator();
        ImGui.TextDisabled(line ? "Text on Screen" : "Command Button");
        ImGui.SetNextItemWidth(300);
        var name = draft.Name;
        if (ImGui.InputTextWithHint("Name", line ? "Zone, or leave it blank" : "Wave", ref name, QuickButtons.NameMax)) draft.Name = name;
        ImGui.SetNextItemWidth(300);
        var text = draft.Target;
        if (ImGui.InputTextWithHint(line ? "Shows" : "Runs", line ? "{zone}, {visitors}, or your own words" : "/wave", ref text, QuickButtons.TextMax)) draft.Target = text;
        if (line) ImGui.TextDisabled("Help lists the {tokens}. The Plugins window adds other plugins' values with + Screen.");
        var problem = QuickButtons.Problem(draft);
        ImGui.BeginDisabled(problem is not null);
        if (ImGui.Button("Save"))
        {
            (editing.Name, editing.Target) = (draft.Name.Trim(), draft.Target.Trim());
            if (!cfg.Quick.Contains(editing)) cfg.Quick.Add(editing);
            editing = null;
            next = 0;
            cfg.Save();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel")) editing = null;
        if (problem is not null && draft.Target.Length > 0) { ImGui.SameLine(); ImGui.TextDisabled(problem); }
    }

    private void Button(Configuration cfg, QuickButton button)
    {
        var engine = plugin.Engine;
        var folder = FlowSwitch.FolderOf(button.Target);
        var flow = folder is null ? FlowSwitch.FlowById(button.Target) : null;
        var name = folder is not null ? Folders.Leaf(folder) : flow!.Name;
        var on = folder is not null ? FlowSwitch.FolderOn(cfg.FoldersOff, folder) : flow!.Enabled;
        var running = flow is not null && engine.IsActive(flow.Id);
        var missing = flow is not null && Catalog.Missing(flow).Count > 0;

        ImGui.PushID(button.Target);
        var faded = button.Act == QuickButtons.Switch && !on;
        if (running) ImGui.PushStyleColor(ImGuiCol.Text, Ui.Green);
        else if (faded) ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        var clicked = ImGui.Button(name.Length == 0 ? "(no name)" : name);
        if (running || faded) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(missing ? "Needs a look first: " + Catalog.Missing(flow!)[0]
                : button.Act switch
                {
                    QuickButtons.Run => "Click to run it once.",
                    QuickButtons.Try => running ? "Click to stop it." : "Click to run it for a minute.",
                    _ => on ? "On. Click to switch it off." : "Off. Click to switch it on.",
                });
        }
        if (clicked) Click(cfg, button, folder, flow, on, missing);
        Menu(cfg, button);
        ImGui.PopID();
    }

    private void Click(Configuration cfg, QuickButton button, string? folder, FlowItem? flow, bool on, bool missing)
    {
        if (folder is not null)
        {
            if (FlowSwitch.SetFolder(cfg.FoldersOff, folder, !on)) cfg.Save();
            return;
        }
        // Switching off is always fine. Anything else needs a flow that is filled in.
        if (missing && !(button.Act == QuickButtons.Switch && on)) { plugin.OpenFlow(flow!.Id); return; }
        switch (button.Act)
        {
            case QuickButtons.Run: plugin.Engine.RunOnce(flow!); break;
            case QuickButtons.Try when plugin.Engine.IsActive(flow!.Id): plugin.Engine.Stop(flow!, true); break;
            case QuickButtons.Try: plugin.Engine.Try(flow!); break;
            default: flow!.Enabled = !on; cfg.Save(); break;
        }
    }

    private void Menu(Configuration cfg, QuickButton? button)
    {
        if (!ImGui.BeginPopupContextItem("quick")) return;
        if (button is not null)
        {
            if (QuickButtons.Free(button))
            {
                if (ImGui.Selectable("Edit...")) Edit(button, button.Act);
                ImGui.Separator();
            }
            else if (FlowSwitch.FolderOf(button.Target) is null)
            {
                foreach (var (key, label) in QuickButtons.Acts)
                    if (ImGui.MenuItem(label, string.Empty, button.Act == key) && button.Act != key) { button.Act = key; cfg.Save(); }
                if (ImGui.Selectable("Open in Starflow")) plugin.OpenFlow(button.Target);
                ImGui.Separator();
            }
            if (ImGui.Selectable(cfg.QuickStacked ? "Move Up" : "Move Left")) { QuickButtons.Move(cfg.Quick, button, -1); cfg.Save(); }
            if (ImGui.Selectable(cfg.QuickStacked ? "Move Down" : "Move Right")) { QuickButtons.Move(cfg.Quick, button, 1); cfg.Save(); }
            if (ImGui.Selectable(button.Act == QuickButtons.Line ? "Remove Text" : "Remove Button")) { cfg.Quick.Remove(button); if (editing == button) editing = null; cfg.Save(); }
            ImGui.Separator();
        }
        if (ImGui.Selectable("Add Text...")) Edit(null, QuickButtons.Line);
        if (ImGui.Selectable("Add a Command Button...")) Edit(null, QuickButtons.Command);
        ImGui.Separator();
        if (ImGui.MenuItem("Lock in Place", string.Empty, cfg.QuickLocked)) { cfg.QuickLocked = !cfg.QuickLocked; cfg.Save(); }
        if (ImGui.MenuItem("Stack Them", string.Empty, cfg.QuickStacked)) { cfg.QuickStacked = !cfg.QuickStacked; cfg.Save(); }
        if (ImGui.Selectable("Hide the Bar")) { cfg.ShowQuick = false; cfg.Save(); }
        ImGui.EndPopup();
    }
}
