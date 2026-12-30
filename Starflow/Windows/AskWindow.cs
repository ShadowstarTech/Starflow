using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

public sealed class AskWindow : Window
{
    private readonly Plugin plugin;

    public AskWindow(Plugin plugin) : base("Starflow Prompts###FlowAsk")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360, 180),
            MaximumSize = new Vector2(640, 480),
        };
    }

    public override void Draw()
    {
        var engine = plugin.Engine;
        var links = Links.Waiting(DateTime.UtcNow);
        if (engine.Waiting == 0 && links.Count == 0)
        {
            ImGui.TextDisabled("Nothing is waiting.");
            return;
        }

        foreach (var ask in links.ToArray())
        {
            ImGui.PushID(ask.Url);
            ImGui.TextUnformatted($"Open a page on {ask.Site}?");
            ImGui.TextDisabled(ask.Who.Length > 0 ? $"{ask.Who} sent it. Open it only if you trust them." : "From one of your flows.");
            ImGui.PushTextWrapPos();
            ImGui.TextUnformatted(ask.Url);
            ImGui.PopTextWrapPos();
            if (ImGui.Button("Open in Browser")) { Dalamud.Utility.Util.OpenLink(ask.Url); Links.Done(ask); }
            ImGui.SameLine();
            if (ImGui.Button("Copy")) ImGui.SetClipboardText(ask.Url);
            ImGui.SameLine();
            if (ImGui.Button("No Thanks")) Links.Done(ask);
            ImGui.Separator();
            ImGui.PopID();
        }

        foreach (var question in engine.Questions)
        {
            ImGui.PushID(question.Card.Id);
            ImGui.TextWrapped(question.Text);
            ImGui.TextDisabled($"{question.FlowName}, {System.Math.Ceiling(question.LeftSec):0} sec left");
            foreach (var answer in question.Answers)
            {
                if (ImGui.Button(answer)) engine.Reply(question, answer);
                ImGui.SameLine();
            }
            ImGui.NewLine();
            ImGui.Separator();
            ImGui.PopID();
        }

        foreach (var confirm in engine.Confirms.ToArray())
        {
            ImGui.PushID(confirm.Card.Id);
            ImGui.TextUnformatted($"{confirm.FlowName}: {confirm.Card.Label}");
            if (confirm.Card.Type == CardType.PlayerAction && confirm.Card.Value.Length > 0) ImGui.TextWrapped(confirm.Card.Value);
            ImGui.TextDisabled("This card asked for a yes before it runs.");
            if (ImGui.Button("Yes")) engine.Answer(confirm, true);
            ImGui.SameLine();
            if (ImGui.Button("No")) engine.Answer(confirm, false);
            ImGui.Separator();
            ImGui.PopID();
        }

        foreach (var id in engine.Pending.ToArray())
        {
            var flow = plugin.Configuration.Flows.Find(f => f.Id == id);
            if (flow is null) continue;
            ImGui.PushID(id);
            ImGui.TextUnformatted(flow.Name);
            if (!string.IsNullOrWhiteSpace(flow.Notes)) ImGui.TextDisabled(flow.Notes);
            if (ImGui.Button("Run")) engine.Accept(id);
            ImGui.SameLine();
            if (ImGui.Button("Skip")) engine.Decline(id);
            ImGui.SameLine();
            ImGui.TextDisabled("Skip holds it until When goes false.");
            ImGui.Separator();
            ImGui.PopID();
        }
    }
}
