using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// What happened, what was deleted, the backups, and whether everything works.
public sealed class ActivityWindow : Window
{
    private readonly Plugin plugin;
    private string search = string.Empty;
    private string? flowId;
    private string? openTab;
    private List<Backups.Entry> backups = [];
    private List<FlowItem> inside = [];
    private string? opened;
    private string message = string.Empty;

    public ActivityWindow(Plugin plugin) : base("Starflow Activity###FlowActivity")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(520, 320), MaximumSize = new Vector2(2000, 2000) };
    }

    public void Show(FlowItem? flow)
    {
        flowId = flow?.Id;
        openTab = "Activity";
        IsOpen = true;
    }

    public void ShowCheck()
    {
        openTab = "Self-Check";
        SelfCheck.Run(plugin);
        IsOpen = true;
    }

    public override void Draw()
    {
        if (!ImGui.BeginTabBar("activity")) return;
        Tab("Activity", DrawLog);
        Tab("Deleted", DrawDeleted);
        Tab("Backups", DrawBackups);
        Tab("Self-Check", DrawCheck);
        ImGui.EndTabBar();
        openTab = null;
    }

    private void Tab(string name, Action draw)
    {
        var open = true;
        if (!ImGui.BeginTabItem(name, ref open, openTab == name ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) return;
        if (ImGui.BeginChild("body", ImGui.GetContentRegionAvail(), false))
        {
            ImGui.PushTextWrapPos(0);
            draw();
            ImGui.PopTextWrapPos();
        }
        ImGui.EndChild();
        ImGui.EndTabItem();
    }

    // ---------- activity ----------

    private void DrawLog()
    {
        var log = plugin.Engine.Log;
        ImGui.SetNextItemWidth(220);
        ImGui.InputTextWithHint("##search", "Search: failed, a flow, a card", ref search, 60);
        ImGui.SameLine();
        var one = flowId is null ? null : plugin.Configuration.Flows.Find(f => f.Id == flowId);
        if (one is not null)
        {
            if (ImGui.Button("Show All Flows")) flowId = null;
            ImGui.SameLine();
        }
        if (ImGui.Button("Copy")) ImGui.SetClipboardText(string.Join('\n', log.Find(search, flowId).Reverse().Select(l => l.Line)));
        Ui.Tip("Copies the lines shown. They can include names and messages, so check before you post them.");
        ImGui.SameLine();
        if (ImGui.Button("Clear")) log.Clear();
        ImGui.TextDisabled(one is null ? "Newest first. Kept until the game closes, on this PC only." : $"Only {one.Name}. Newest first.");
        ImGui.Separator();
        var any = false;
        foreach (var line in log.Find(search, flowId))
        {
            any = true;
            ImGui.TextDisabled($"{line.At:HH:mm:ss}");
            ImGui.SameLine();
            ImGui.TextColored(ColorOf(line.What), line.Word);
            ImGui.SameLine();
            ImGui.TextWrapped((one is null ? line.Flow + (line.Detail.Length > 0 ? " · " : string.Empty) : string.Empty) + line.Detail + (line.Count > 1 ? $"  ×{line.Count}" : string.Empty));
        }
        if (!any) ImGui.TextDisabled(log.Lines.Count == 0 ? "Nothing yet. Flows show up here as they start, run cards, and stop." : "Nothing matches.");
    }

    private static Vector4 ColorOf(Did what) => what switch
    {
        Did.Started => Ui.Green,
        Did.Failed => Ui.Red,
        Did.Asked or Did.Skipped => Ui.Amber,
        Did.PutBack or Did.Ran => Ui.Teal,
        _ => Ui.Grey,
    };

    // ---------- deleted ----------

    private void DrawDeleted()
    {
        var cfg = plugin.Configuration;
        ImGui.TextDisabled($"The last {Trash.Max} flows you deleted. Bring one back and it comes in off.");
        ImGui.Separator();
        if (cfg.Deleted.Count == 0) ImGui.TextDisabled("Nothing here.");
        DeletedFlow? back = null;
        foreach (var entry in cfg.Deleted)
        {
            ImGui.PushID(entry.Flow.Id);
            if (ImGui.SmallButton("Bring Back")) back = entry;
            ImGui.SameLine();
            ImGui.TextUnformatted(entry.Flow.Name);
            ImGui.SameLine();
            ImGui.TextDisabled($"{entry.When:ddd d MMM, HH:mm} · {entry.Flow.Cards.Count} cards");
            ImGui.PopID();
        }
        if (back is not null)
        {
            var flow = Trash.Restore(cfg.Deleted, cfg.Flows, back);
            cfg.Save();
            plugin.OpenFlow(flow.Id);
        }
        if (cfg.Deleted.Count == 0) return;
        ImGui.Spacing();
        if (ImGui.Button("Empty") && ImGui.GetIO().KeyShift) { cfg.Deleted.Clear(); cfg.Save(); }
        Ui.Tip("Hold Shift and click. After this, only a backup can bring them back.");
    }

    // ---------- backups ----------

    private void DrawBackups()
    {
        var cfg = plugin.Configuration;
        ImGui.TextDisabled($"A copy of all your flows, once a day, kept for {BackupNames.KeepDaily} days.");
        if (ImGui.Button("Back Up Now")) { Backups.Now(cfg, out message); backups = Backups.List(); }
        ImGui.SameLine();
        if (ImGui.Button("Refresh") || (backups.Count == 0 && ImGui.IsWindowAppearing())) backups = Backups.List();
        ImGui.SameLine();
        if (ImGui.Button("Open Folder"))
        {
            System.IO.Directory.CreateDirectory(Backups.Folder);
            Dalamud.Utility.Util.OpenLink(Backups.Folder);
        }
        if (message.Length > 0) ImGui.TextWrapped(message);
        ImGui.Separator();
        if (backups.Count == 0) ImGui.TextDisabled("No backups yet.");
        foreach (var entry in backups)
        {
            var name = entry.Daily ? $"{entry.At:ddd d MMM yyyy}" : $"{entry.At:ddd d MMM yyyy, HH:mm}";
            if (ImGui.Selectable($"{name}##{entry.Path}", opened == entry.Path))
            {
                opened = opened == entry.Path ? null : entry.Path;
                if (opened is not null && !Backups.TryRead(entry, out inside, out var error)) message = "Could not read it: " + error;
            }
            if (opened != entry.Path) continue;
            ImGui.Indent();
            DrawBackup(cfg);
            ImGui.Unindent();
        }
    }

    private void DrawBackup(Configuration cfg)
    {
        var gone = inside.Where(f => !cfg.Flows.Exists(have => have.Id == f.Id)).ToList();
        ImGui.TextDisabled($"{inside.Count} flows, {gone.Count} of them not in your list now.");
        if (gone.Count > 0 && ImGui.Button("Add the Missing Ones"))
        {
            foreach (var flow in gone) Bring(cfg, flow);
            cfg.Save();
            message = $"Added {gone.Count}. They are off.";
        }
        if (gone.Count > 0) ImGui.SameLine();
        if (ImGui.Button("Put It All Back") && ImGui.GetIO().KeyShift)
        {
            // What you have now is kept first, so this can be undone too.
            if (!Backups.Now(cfg, out message)) return;
            foreach (var flow in cfg.Flows.ToList()) plugin.Engine.Forget(flow);
            cfg.Flows.Clear();
            SavedLists.Arrive(cfg.Lists, inside);
            cfg.Flows.AddRange(inside);
            cfg.Save();
            message = $"Put back {inside.Count} flows. What you had is in a new backup.";
            backups = Backups.List();
            opened = null;
            return;
        }
        Ui.Tip("Hold Shift and click. Replaces all your flows with this copy. Your current ones are backed up first.");
        foreach (var flow in inside)
        {
            ImGui.PushID(flow.Id);
            if (ImGui.SmallButton("Add")) { plugin.OpenFlow(Bring(cfg, flow).Id); cfg.Save(); }
            Ui.Tip("Adds this one to your list, switched off. Nothing is replaced.");
            ImGui.SameLine();
            ImGui.TextUnformatted(flow.Name);
            if (gone.Contains(flow)) { ImGui.SameLine(); ImGui.TextColored(Ui.Amber, "not in your list"); }
            ImGui.PopID();
        }
    }

    // A copy, so adding the same one twice gives two flows and not one shared by both.
    private static FlowItem Bring(Configuration cfg, FlowItem flow)
    {
        if (!Share.TryRead(Share.One(flow), out var copies, out _)) return flow;
        var copy = copies[0];
        copy.Enabled = false;
        if (cfg.Flows.Exists(f => f.Id == copy.Id))
        {
            copy.Id = Guid.NewGuid().ToString("N");
            foreach (var card in copy.Cards) card.Id = Guid.NewGuid().ToString("N");
        }
        SavedLists.Arrive(cfg.Lists, [copy]);
        cfg.Flows.Add(copy);
        return copy;
    }

    // ---------- self-check ----------

    private void DrawCheck()
    {
        ImGui.TextDisabled("Checks that each part of Starflow works. Handy after a game patch.");
        if (ImGui.Button("Check Again") || SelfCheck.Results.Count == 0) SelfCheck.Run(plugin);
        ImGui.SameLine();
        if (ImGui.Button("Copy Results")) ImGui.SetClipboardText($"Starflow {Plugin.AppVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}\n" + string.Join('\n', SelfCheck.Results.Select(r => $"{r.Word}\t{r.Name}\t{r.Detail}")));
        ImGui.SameLine();
        if (ImGui.Button("Try Sound, Toast, and Speech"))
        {
            Alerts.Sound(1);
            Alerts.Toast("Starflow: this is a toast.");
            Speech.Say("This is Starflow.", 80, out _);
        }
        ImGui.Separator();
        foreach (var result in SelfCheck.Results)
        {
            ImGui.TextColored(result.Ok switch { true => Ui.Green, false => Ui.Red, _ => Ui.Amber }, result.Word);
            ImGui.SameLine(76);
            ImGui.TextUnformatted(result.Name);
            ImGui.SameLine(236);
            ImGui.TextWrapped(result.Detail);
        }
    }
}
