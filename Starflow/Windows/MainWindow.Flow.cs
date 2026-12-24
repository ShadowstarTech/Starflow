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
            ImGui.TextWrapped("When decides. Do runs on the way in. Until can end it early. After runs on the way out, then Revert puts slotted values back.");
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
        Ui.Tip("What happens when When comes true. Prompt offers the flow in Prompts and waits for a yes. Auto starts it. Untick On to keep it from starting.");
        Next(90);
        var stop = (int)flow.OnStop;
        ImGui.SetNextItemWidth(90);
        string[] stops = ["Revert", "Keep"];
        if (Ui.Combo("##stop", ref stop, stops, stops.Length)) { flow.OnStop = (StopMode)stop; cfg.Save(); }
        Ui.Tip("Revert puts back settings, status, glamour, and Penumbra mods this flow changed, after After runs. Keep leaves them.");
        NextButton("Run Once");
        if (ImGui.Button("Run Once")) plugin.Engine.RunOnce(flow);
        Ui.Tip("One-shot. Runs Do now without turning the flow on. Slotted cards are skipped unless the flow is on.");
        NextButton("Stop");
        if (ImGui.Button("Stop")) plugin.Engine.Stop(flow, false);
        Ui.Tip("Runs After and reverts. The flow stays off until When goes false.");
        NextButton("Hide Dry Run");
        if (ImGui.Button(dryFor == flow.Id ? "Hide Dry Run" : "Dry Run")) dryFor = dryFor == flow.Id ? null : flow.Id;
        Ui.Tip("Shows what each stage would send, in order, with timings. Nothing is sent.");

        var on = engine.IsActive(flow.Id);
        var state = engine.StopsIn(flow) is { } left ? ($"On, stops in {left:0} s unless When comes true again", Amber)
            : on ? ("On", Green)
            : engine.Pending.Contains(flow.Id) ? ("Waiting for a yes in Prompts", Amber)
            : engine.IsHeld(flow.Id) ? ("Held until When goes false", Amber)
            : engine.IsRunning(flow.Id) ? ("Finishing", Teal)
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

        var name = flow.Name;
        ImGui.SetNextItemWidth(Field("Name", 220));
        if (ImGui.InputText("Name", ref name, 80)) { flow.Name = name; cfg.Save(); }
        Next(90 + ImGui.CalcTextSize("Priority").X + 8);
        var priority = flow.Priority;
        ImGui.SetNextItemWidth(Field("Priority", 90));
        if (ImGui.InputInt("Priority", ref priority)) { flow.Priority = priority; cfg.Save(); }
        Ui.Tip("Higher priority wins a slot two flows both want.");

        var folder = flow.Folder;
        ImGui.SetNextItemWidth(Field("Folder", 220));
        if (ImGui.InputText("Folder", ref folder, 80)) { flow.Folder = folder; cfg.Save(); }
        Next(120 + ImGui.CalcTextSize("Hold to Start").X + 8);
        var hold = flow.HoldSec;
        ImGui.SetNextItemWidth(Field("Hold to Start", 120));
        if (ImGui.DragFloat("Hold to Start", ref hold, 0.5f, 0, 7200, "%.1f s")) { flow.HoldSec = System.Math.Clamp(hold, 0, 7200); cfg.Save(); }
        Ui.Tip("When must stay true this long before Do runs. Drag, or double-click to type. 900 is 15 minutes.");
        var linger = flow.LingerSec;
        ImGui.SetNextItemWidth(Field("Hold to Stop", 120));
        if (ImGui.DragFloat("Hold to Stop", ref linger, 0.5f, 0, 7200, "%.1f s")) { flow.LingerSec = System.Math.Clamp(linger, 0, 7200); cfg.Save(); }
        Ui.Tip("When must stay false this long before the flow stops. If it comes true again in that time, nothing happens: After does not run, nothing is put back, and Do does not start over. Until still stops the flow right away.");
        Next(120 + ImGui.CalcTextSize("Cooldown").X + 8);
        var cooldown = flow.CooldownSec;
        ImGui.SetNextItemWidth(Field("Cooldown", 120));
        if (ImGui.DragFloat("Cooldown", ref cooldown, 1f, 0, 86400, "%.0f s")) { flow.CooldownSec = System.Math.Clamp(cooldown, 0, 86400); cfg.Save(); }
        Ui.Tip("At most one start in this many seconds. Use it when other people can set the flow off. 0 is no limit.");

        var quiet = flow.IgnoreQuiet ? 1 : 0;
        string[] quiets = ["Use Quiet Options", "Ignore Quiet Options"];
        ImGui.SetNextItemWidth(Field("Quiet", 220));
        if (Ui.Combo("Quiet", ref quiet, quiets, quiets.Length)) { flow.IgnoreQuiet = quiet == 1; cfg.Save(); }
        Ui.Tip("Quiet options in Settings hold flows in combat, cutscenes, duties, and zone lines. A duty flow should ignore them.");

        var notes = flow.Notes;
        if (ImGui.InputTextMultiline("##notes", ref notes, 600, new Vector2(-1, 44))) { flow.Notes = notes; cfg.Save(); }
        Ui.Tip("Notes. Shown when you hover the flow in the list.");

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
            ImGui.TextDisabled("Dry run. Each stage in the order it would happen. Nothing is sent.");
            foreach (var line in engine.Dry(flow))
            {
                if (line.StartsWith("Stage", StringComparison.Ordinal)) ImGui.TextColored(Teal, line);
                else ImGui.TextUnformatted(line);
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Publish...")) OpenPublish(flow);
        Tip("Share this flow with other players. You see what goes out before it is sent. No account needed.");
        ImGui.SameLine();
        if (ImGui.Button("Copy Code"))
        {
            ImGui.SetClipboardText(Share.Code([flow], out var blanked));
            copyMessage = blanked > 0 ? $"Copied. {blanked} webhook URL{(blanked == 1 ? " was" : "s were")} left out." : "Copied a one-line share code.";
        }
        Tip("One line, starting SF1., to paste in a post or message. Webhook URLs are left out.");
        ImGui.SameLine();
        if (ImGui.Button("Copy JSON")) { ImGui.SetClipboardText(Share.One(flow)); copyMessage = "Copied JSON."; }
        Tip("Readable JSON, for the flows folder on GitHub or a backup. Webhook URLs are kept.");
        ImGui.SameLine();
        if (ImGui.Button("Duplicate") && Share.TryRead(Share.One(flow), out var copies, out _))
        {
            var copy = copies[0];
            copy.Id = Guid.NewGuid().ToString("N");
            foreach (var card in copy.Cards) card.Id = Guid.NewGuid().ToString("N");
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
        Ui.Tip("Hold Shift and click to delete. The last 20 are kept under Activity, Deleted, in case you want one back.");
        if (copyMessage.Length > 0) ImGui.TextDisabled(copyMessage);
    }
}
