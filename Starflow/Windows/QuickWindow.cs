using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// Quick Buttons: a small bar for the flows and folders you picked. It stays on screen until you hide it.
public sealed class QuickWindow : Window
{
    private readonly Plugin plugin;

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
            ImGui.TextDisabled("Right-click a flow or folder in Starflow to add it here.");
            Menu(cfg, null);
            return;
        }
        for (var i = 0; i < shown.Count; i++)
        {
            if (i > 0 && !cfg.QuickStacked) ImGui.SameLine();
            Button(cfg, shown[i]);
        }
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
            if (FlowSwitch.FolderOf(button.Target) is null)
            {
                foreach (var (key, label) in QuickButtons.Acts)
                    if (ImGui.MenuItem(label, string.Empty, button.Act == key) && button.Act != key) { button.Act = key; cfg.Save(); }
                if (ImGui.Selectable("Open in Starflow")) plugin.OpenFlow(button.Target);
                ImGui.Separator();
            }
            if (ImGui.Selectable(cfg.QuickStacked ? "Move Up" : "Move Left")) { QuickButtons.Move(cfg.Quick, button, -1); cfg.Save(); }
            if (ImGui.Selectable(cfg.QuickStacked ? "Move Down" : "Move Right")) { QuickButtons.Move(cfg.Quick, button, 1); cfg.Save(); }
            if (ImGui.Selectable("Remove Button")) { cfg.Quick.Remove(button); cfg.Save(); }
            ImGui.Separator();
        }
        if (ImGui.MenuItem("Lock in Place", string.Empty, cfg.QuickLocked)) { cfg.QuickLocked = !cfg.QuickLocked; cfg.Save(); }
        if (ImGui.MenuItem("Stack Them", string.Empty, cfg.QuickStacked)) { cfg.QuickStacked = !cfg.QuickStacked; cfg.Save(); }
        if (ImGui.Selectable("Hide the Bar")) { cfg.ShowQuick = false; cfg.Save(); }
        ImGui.EndPopup();
    }
}
