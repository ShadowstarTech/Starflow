using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The middle: one flow, its options, and its four sections.
public sealed partial class MainWindow
{
    private void DrawGraph(Configuration cfg)
    {
        var flow = cfg.Flows.Find(f => f.Id == selectedId);
        if (flow is null)
        {
            ImGui.TextDisabled("Pick a flow, or add one.");
            if (cfg.Deleted.Count > 0 && ImGui.Button($"Bring Back {cfg.Deleted[0].Flow.Name}"))
            {
                OpenFlow(Trash.Restore(cfg.Deleted, cfg.Flows, cfg.Deleted[0]).Id);
                cfg.Save();
            }
            if (cfg.Flows.Count == 0)
            {
                ImGui.Spacing();
                if (ImGui.Button("Build It With Me")) OpenGuide();
                Ui.Tip("Answer three questions in plain words, and Starflow makes the flow.");
                ImGui.SameLine();
                if (ImGui.Button("Get Started")) OpenStarter();
                Ui.Tip("Tick what you care about, and Starflow adds flows for it. They come in switched off.");
                ImGui.Spacing();
            }
            ImGui.TextWrapped("When decides. Do runs at the start. Until can end it early. After runs at the end, and then your old settings come back.");
            return;
        }

        var engine = plugin.Engine;
        var missing = Catalog.Missing(flow);
        var enabled = flow.Enabled;
        if (missing.Count > 0 && !enabled) ImGui.BeginDisabled();
        if (ImGui.Checkbox("On", ref enabled)) { flow.Enabled = enabled; cfg.Save(); }
        if (missing.Count > 0 && !enabled)
        {
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Fix what the flow lists first: " + missing[0]);
        }
        Next(90);
        var mode = flow.Mode == RunMode.Auto ? 1 : 0;
        ImGui.SetNextItemWidth(90);
        string[] modes = ["Prompt", "Auto"];
        if (Ui.Combo("##mode", ref mode, modes, modes.Length)) { flow.Mode = mode == 1 ? RunMode.Auto : RunMode.Ask; cfg.Save(); }
        Ui.Tip("Prompt asks you before the flow starts. Auto starts it by itself.");
        Next(90);
        var stop = (int)flow.OnStop;
        ImGui.SetNextItemWidth(90);
        string[] stops = ["Revert", "Keep"];
        if (Ui.Combo("##stop", ref stop, stops, stops.Length)) { flow.OnStop = (StopMode)stop; cfg.Save(); }
        var stays = flow.Active(Section.Do).Where(c => !CardType.IsSlotted(c) && CardTable.Find(c.Type) is { Lasts: true }).Select(c => "\n- " + c.Title).ToList();
        Ui.Tip("Revert puts everything back the way it was before the flow started. Keep leaves it."
            + (stays.Count == 0 ? string.Empty : "\nRevert can't undo these, so add a card to After:" + string.Concat(stays)));
        NextButton("Run Once");
        if (ImGui.Button("Run Once")) plugin.Engine.RunOnce(flow);
        Ui.Tip("Runs Do once, right now. Cards that would need to be put back are skipped unless the flow is on.");
        NextButton("Try It");
        if (missing.Count > 0) ImGui.BeginDisabled();
        if (ImGui.Button("Try It")) plugin.Engine.Try(flow);
        if (missing.Count > 0) ImGui.EndDisabled();
        Ui.Tip("Runs the flow for a minute as if When were true, then stops it and puts things back. It doesn't have to be on.");
        NextButton("Stop");
        if (ImGui.Button("Stop")) plugin.Engine.Stop(flow, false);
        Ui.Tip("Runs After and puts things back. The flow stays off until When goes false.");
        NextButton("Hide Dry Run");
        if (ImGui.Button(dryFor == flow.Id ? "Hide Dry Run" : "Dry Run")) dryFor = dryFor == flow.Id ? null : flow.Id;
        Ui.Tip("Shows what the flow would do and when. Nothing is sent.");

        var on = engine.IsActive(flow.Id);
        var state = engine.TryLeft(flow.Id) is > 0 and var trial ? ($"Trying it, {Timing.Say(System.Math.Ceiling(trial))} left", Teal)
            : engine.StopsIn(flow) is { } left ? ($"On, stops in {Timing.Say(System.Math.Ceiling(left))} unless When comes true again", Amber)
            : on ? ("On", Green)
            : engine.Pending.Contains(flow.Id) ? ("Waiting for a yes in Prompts", Amber)
            : engine.IsHeld(flow.Id) ? ("Held until When goes false", Amber)
            : engine.IsRunning(flow.Id) ? ("Finishing", Teal)
            : flow.Enabled && engine.RestsIn(flow) is { } resting ? ($"Resting: folder {resting} is off", Ui.Grey)
            : ("Not running", Ui.Grey);
        Ui.Dot(on, state.Item2);
        ImGui.SameLine();
        ImGui.TextColored(state.Item2, state.Item1);
        if (engine.Log.Find(null, flow.Id).FirstOrDefault() is { } latest)
        {
            Next(ImGui.CalcTextSize("Activity").X + 12);
            if (ImGui.SmallButton("Activity")) plugin.OpenActivity(flow);
            Ui.Tip("Last: " + latest.Line);
        }
        foreach (var line in missing) ImGui.TextColored(Amber, line);
        if (SharedIndex.Newer(SharedFlows.Entries, flow) is { } newer) DrawNewer(cfg, flow, newer);

        DrawFlowOptions(cfg, flow);

        ImGui.Spacing();
        var boxes = new List<(Vector2 Top, Vector2 Bottom)>();
        DrawSection(cfg, flow, Section.When, boxes);
        DrawSection(cfg, flow, Section.Do, boxes);
        DrawSection(cfg, flow, Section.Until, boxes);
        DrawSection(cfg, flow, Section.After, boxes);
        var draw = ImGui.GetWindowDrawList();
        var color = ImGui.GetColorU32(new Vector4(0.45f, 0.75f, 0.68f, 0.9f));
        for (var i = 1; i < boxes.Count; i++)
        {
            draw.AddLine(boxes[i - 1].Bottom, boxes[i].Top, color, 2f);
            draw.AddTriangleFilled(boxes[i].Top, boxes[i].Top + new Vector2(-5, -7), boxes[i].Top + new Vector2(5, -7), color);
        }

        if (dryFor == flow.Id)
        {
            ImGui.Spacing();
            ImGui.TextDisabled("What the flow would do, in order. Nothing is sent.");
            foreach (var line in engine.Dry(flow))
            {
                if (line.StartsWith("Stage", StringComparison.Ordinal)) ImGui.TextColored(Teal, line);
                else ImGui.TextUnformatted(line);
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Publish...")) OpenPublish(flow);
        Tip("Share this flow with everyone. You see what goes out first.");
        ImGui.SameLine();
        if (ImGui.Button("Copy Code"))
        {
            ImGui.SetClipboardText(Share.Code([flow], out var blanked));
            copyMessage = blanked > 0 ? $"Copied. {blanked} private link{(blanked == 1 ? " or file was" : "s or files were")} left out." : "Copied a one-line share code.";
        }
        Tip("One line to paste in a post or message. Webhook URLs and paths to your sound files are left out.");
        ImGui.SameLine();
        if (ImGui.Button("Copy JSON")) { ImGui.SetClipboardText(Share.One(flow)); copyMessage = "Copied JSON."; }
        Tip("A readable copy, good for a backup. Webhook URLs and file paths are kept, so keep it private.");
        ImGui.SameLine();
        if (ImGui.Button("Duplicate") && Share.TryRead(Share.One(flow), out var copies, out _))
        {
            var copy = copies[0];
            FlowSwitch.Renew(copies);
            copy.Name += " copy";
            copy.Enabled = false;
            Add(cfg, copy);
        }
        ImGui.SameLine();
        if (ImGui.Button("Delete Flow") && ImGui.GetIO().KeyShift)
        {
            plugin.Engine.Forget(flow);
            cfg.Flows.Remove(flow);
            Trash.Put(cfg.Deleted, flow, DateTime.Now);
            selectedId = null;
            selectedCard = null;
            cfg.Save();
        }
        Ui.Tip("Hold Shift and click. The last 20 stay under Activity, Deleted.");
        if (copyMessage.Length > 0) ImGui.TextDisabled(copyMessage);
    }

    private bool moreOptions;

    // Simple shows the name and folder, unless one of the others is in use.
    private void DrawFlowOptions(Configuration cfg, FlowItem flow)
    {
        var used = flow.Priority != 0 || flow.CooldownSec > 0 || flow.HoldSec > 0 || flow.LingerSec > 0 || flow.IgnoreQuiet || flow.Notes.Trim().Length > 0;
        if (cfg.Simple && !moreOptions && !used)
        {
            ImGui.SetNextItemWidth(190);
            var name = flow.Name;
            if (ImGui.InputTextWithHint("Name", "Example: Mailbox Helper", ref name, 80)) { flow.Name = name; cfg.Save(); }
            ImGui.SetNextItemWidth(190);
            var folder = flow.Folder;
            if (ImGui.InputTextWithHint("Folder", "Example: Town/Housing", ref folder, 80)) { flow.Folder = folder; cfg.Save(); }
            if (ImGui.SmallButton("More Options")) moreOptions = true;
            Ui.Tip("Priority, cooldown, holds, quiet, and notes.");
            return;
        }
        DrawAllOptions(cfg, flow);
        if (cfg.Simple && !used && ImGui.SmallButton("Fewer Options")) moreOptions = false;
    }

    // Two columns that line up, each box with its label after it. A narrow column stacks them.
    private static void DrawAllOptions(Configuration cfg, FlowItem flow)
    {
        const float between = 14, rightBox = 100, leftMost = 190, leftLeast = 110;
        var gap = ImGui.GetStyle().ItemInnerSpacing.X;
        var leftLabel = Widest("Folder", "Name", "Hold to Start", "Quiet") + gap;
        var rightLabel = Widest("Priority", "Cooldown", "Hold to Stop") + gap;
        var avail = ImGui.GetContentRegionAvail().X;
        var room = avail - leftLabel - rightLabel - between - rightBox;
        var two = !Ui.Wrap || room >= leftLeast;
        var leftBox = !Ui.Wrap ? leftMost : Math.Clamp(two ? room : avail - leftLabel, 60, leftMost);
        var second = ImGui.GetCursorPosX() + leftBox + leftLabel + between;

        Left();
        var folder = flow.Folder;
        if (ImGui.InputTextWithHint("Folder", "Example: Town/Housing", ref folder, 80)) { flow.Folder = folder; cfg.Save(); }
        Ui.Tip("Where the flow sits in the list. A / puts one folder inside another.");
        Right();
        var priority = flow.Priority;
        if (ImGui.InputInt("Priority", ref priority)) { flow.Priority = priority; cfg.Save(); }
        Ui.Tip("Higher priority wins a slot two flows both want.");

        Left();
        var name = flow.Name;
        if (ImGui.InputTextWithHint("Name", "Example: Mailbox Helper", ref name, 80)) { flow.Name = name; cfg.Save(); }
        Ui.Tip("What the flow is called in the list, and in commands such as /fl Name.");
        Right();
        var cooldown = flow.CooldownSec;
        if (Ui.Seconds("Cooldown", ref cooldown, 86400, tip: "The shortest time from one start to the next. 0 is no limit.")) { flow.CooldownSec = cooldown; cfg.Save(); }

        Left();
        var hold = flow.HoldSec;
        if (Ui.Seconds("Hold to Start", ref hold, 7200, tip: "When has to stay true this long before the flow starts.")) { flow.HoldSec = hold; cfg.Save(); }
        Right();
        var linger = flow.LingerSec;
        if (Ui.Seconds("Hold to Stop", ref linger, 7200, tip: "When has to stay false this long before the flow stops. If it comes true again in time, nothing happens.")) { flow.LingerSec = linger; cfg.Save(); }

        Left();
        var quiet = flow.IgnoreQuiet ? 1 : 0;
        string[] quiets = ["Use Quiet Options", "Ignore Quiet Options"];
        if (Ui.Combo("Quiet", ref quiet, quiets, quiets.Length)) { flow.IgnoreQuiet = quiet == 1; cfg.Save(); }
        Ui.Tip("Quiet Options in Settings hold flows during things like combat or cutscenes. A duty flow should ignore them.");

        var notes = flow.Notes;
        if (Ui.Paragraph("##notes", "Notes: what this flow is for", ref notes, 600, new Vector2(-1, 44), "Shown when you hover the flow in the list.")) { flow.Notes = notes; cfg.Save(); }

        void Left() => ImGui.SetNextItemWidth(leftBox);

        void Right()
        {
            if (two)
            {
                ImGui.SameLine();
                ImGui.SetCursorPosX(second);
            }
            ImGui.SetNextItemWidth(two ? rightBox : leftBox);
        }
    }

    private static float Widest(params string[] labels) => labels.Max(l => ImGui.CalcTextSize(l).X);
}
