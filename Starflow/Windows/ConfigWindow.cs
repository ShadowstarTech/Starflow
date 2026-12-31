using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin) : base("Starflow Settings###FlowConfig")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 320),
            MaximumSize = new Vector2(700, 640),
        };
    }

    public override void Draw()
    {
        var cfg = plugin.Configuration;
        var changed = false;
        var enabled = cfg.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled)) { cfg.Enabled = enabled; changed = true; }
        ImGui.SameLine();
        SavedSign.Draw(cfg);
        var notify = cfg.NotifyInChat;
        if (ImGui.Checkbox("Chat Notices", ref notify)) { cfg.NotifyInChat = notify; changed = true; }
        var open = cfg.OpenUiOnLoad;
        if (ImGui.Checkbox("Open the Window When the Plugin Loads", ref open)) { cfg.OpenUiOnLoad = open; changed = true; }
        var wrap = cfg.WrapColumns;
        if (ImGui.Checkbox("Wrap Column Contents to Fit", ref wrap)) { cfg.WrapColumns = wrap; changed = true; }
        var simple = cfg.Simple;
        if (ImGui.Checkbox("Simple View", ref simple)) { cfg.Simple = simple; changed = true; }
        Ui.Tip("+ Add lists the most used cards, and a flow shows only its main options. Searching still finds everything.");
        var newer = cfg.LookForNewer;
        if (ImGui.Checkbox("Look for Newer Shared Flows", ref newer)) { cfg.LookForNewer = newer; changed = true; }
        Ui.Tip("Reads the list on GitHub once after the game starts, if you have flows from there. Nothing changes until you say so.");
        ImGui.TextDisabled(wrap ? "Narrow columns wrap and squeeze their contents." : "Narrow columns keep one line and scroll sideways.");
        changed |= Flag("Remember On and Off per Character", cfg.PerCharacterOnOff, v => cfg.PerCharacterOnOff = v);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Each character keeps its own flows switched on.");
        if (cfg.PerCharacterOnOff) ImGui.TextDisabled($"Remembered for {cfg.CharacterOnOff.Count} character{(cfg.CharacterOnOff.Count == 1 ? string.Empty : "s")}. A new character starts from how flows are now.");
        ImGui.Separator();
        ImGui.TextDisabled("On screen:");
        changed |= Flag("Flows in the Server Info Bar", cfg.InfoBar, v => cfg.InfoBar = v);
        Ui.Tip("Shows which flows are on, next to the clock. Click it to open Starflow, or right-click it to pause.");
        changed |= Flag("Banners in GPose and Cutscenes", cfg.BannerAnyway, v =>
        {
            cfg.BannerAnyway = v;
            plugin.ShowInScenes();
        });
        Ui.Tip("Dalamud hides plugins there. With this on, a Banner card still shows. Flows also pause in both, unless you change that below.");
        changed |= Flag("Quick Buttons", cfg.ShowQuick, v => cfg.ShowQuick = v);
        Ui.Tip("A small bar to switch or run flows, run commands, and show text such as {zone} or another plugin's status. Right-click a flow or folder in the list to add it, or right-click the bar. /fl buttons shows or hides it.");
        if (cfg.ShowQuick)
        {
            ImGui.SameLine();
            changed |= Flag("Locked", cfg.QuickLocked, v => cfg.QuickLocked = v);
            ImGui.SameLine();
            changed |= Flag("Stacked", cfg.QuickStacked, v => cfg.QuickStacked = v);
        }
        changed |= Flag("Starflow When You Right-Click a Player", cfg.PlayerMenu, v => cfg.PlayerMenu = v);
        Ui.Tip("Adds or removes them on your regulars and your saved lists of players. Also in Chat 2's menu.");
        ImGui.Separator();
        ImGui.TextDisabled("Pause flows during any of these:");
        ImGui.TextDisabled("A flow that waits for one of these still runs, and so does one set to Ignore Quiet Options.");
        changed |= Flag("Cutscene", cfg.QuietInCutscene, v => cfg.QuietInCutscene = v);
        changed |= Flag("GPose", cfg.QuietInGpose, v => cfg.QuietInGpose = v);
        changed |= Flag("Between Areas", cfg.QuietBetweenAreas, v => cfg.QuietBetweenAreas = v);
        changed |= Flag("Occupied", cfg.QuietWhenOccupied, v => cfg.QuietWhenOccupied = v);
        changed |= Flag("Dead", cfg.QuietWhenDead, v => cfg.QuietWhenDead = v);
        changed |= Flag("Combat", cfg.QuietInCombat, v => cfg.QuietInCombat = v);
        changed |= Flag("Duty", cfg.QuietInDuty, v => cfg.QuietInDuty = v);
        changed |= Flag("You Have a Target", cfg.QuietWhenTargeting, v => cfg.QuietWhenTargeting = v);
        changed |= Flag("A Player Is Targeting You", cfg.QuietWhenTargeted, v => cfg.QuietWhenTargeted = v);
        changed |= Flag("Emoting", cfg.QuietWhenEmoting, v => cfg.QuietWhenEmoting = v);
        changed |= Flag("Another Plugin Is Busy", cfg.QuietWhenPluginBusy, v => cfg.QuietWhenPluginBusy = v);
        ImGui.Separator();
        ImGui.TextDisabled("When a flow in Prompt mode waits for a yes:");
        changed |= Flag("Show a Toast", cfg.PromptToast, v => cfg.PromptToast = v);
        var sound = cfg.PromptSound;
        ImGui.SetNextItemWidth(160);
        if (ImGui.SliderInt("Sound", ref sound, 0, 16, sound == 0 ? "none" : "<se.%d>"))
        {
            cfg.PromptSound = Math.Clamp(sound, 0, 16);
            changed = true;
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("Play") && cfg.PromptSound > 0) Alerts.Sound(cfg.PromptSound);
        Ui.Tip("Only you hear it.");
        ImGui.Separator();
        ImGui.TextDisabled("When you come back from Away, or from another window:");
        changed |= Flag("Show the Tells I Missed", cfg.MissedBox, v => cfg.MissedBox = v);
        ImGui.TextWrapped("This does not work while you are Busy. The game turns those tells away.");
        ImGui.Separator();
        changed |= DrawTemplates(cfg);
        ImGui.Separator();
        ImGui.TextDisabled("Still being tried out:");
        changed |= Flag("Allow Answering Pair Requests", cfg.SyncLinks, v => { cfg.SyncLinks = v; foreach (var link in Bridges.SyncLinks) link.Mend(); });
        ImGui.TextWrapped("For the Pair Request cards. Sync plugins don't share their requests, so Starflow reaches into them, and their updates can break that. A link that doesn't fit any more switches itself off.");
        if (cfg.SyncLinks)
            foreach (var link in Bridges.SyncLinks) ImGui.TextDisabled($"{link.Label}: {Bridges.SyncState(link)}");
        changed |= Flag("Allow Muting One Bard", cfg.MuteBards, v =>
        {
            cfg.MuteBards = v;
            if (!v) BardMute.Stop();
        });
        ImGui.TextWrapped("For the Mute a Bard card. The game has no setting for one player, so Starflow turns down their notes as they play. It could crash the game. If that happens, this switches itself off.");
        ImGui.Separator();
        ImGui.TextDisabled("How often Starflow checks your flows. Logging out stops anything still running.");
        var poll = cfg.PollSec;
        if (ImGui.SliderFloat("Check Every", ref poll, 0.15f, 5f, "%.2f sec"))
        {
            cfg.PollSec = poll;
            changed = true;
        }
        if (changed) cfg.Save();
    }

    private string newTemplate = string.Empty;

    // Saved search comments. The Search comment card picks from these.
    private bool DrawTemplates(Configuration cfg)
    {
        var changed = false;
        ImGui.TextDisabled("Search comment templates. Tokens such as {zone} work here.");
        for (var i = 0; i < cfg.CommentTemplates.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.SmallButton("x"))
            {
                cfg.CommentTemplates.RemoveAt(i);
                changed = true;
                ImGui.PopID();
                break;
            }
            ImGui.SameLine();
            ImGui.TextUnformatted(cfg.CommentTemplates[i]);
            ImGui.PopID();
        }
        ImGui.SetNextItemWidth(-60);
        ImGui.InputTextWithHint("##newTemplate", "In {zone} on {world}", ref newTemplate, ChatSender.CommentMax * 2);
        ImGui.SameLine();
        if (ImGui.Button("Add") && newTemplate.Trim().Length > 0)
        {
            if (!cfg.CommentTemplates.Contains(newTemplate.Trim())) cfg.CommentTemplates.Add(newTemplate.Trim());
            newTemplate = string.Empty;
            changed = true;
        }
        return changed;
    }

    private static bool Flag(string label, bool current, Action<bool> set)
    {
        var value = current;
        if (!ImGui.Checkbox(label, ref value)) return false;
        set(value);
        return true;
    }
}
