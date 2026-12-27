using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// The timers you want to see, in a small box you can drag. It is there only while one runs.
public sealed class TimerWindow : Window
{
    private readonly Plugin plugin;

    public TimerWindow(Plugin plugin) : base("Starflow Timers###FlowTimers")
    {
        this.plugin = plugin;
        IsOpen = true;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        Position = new Vector2(200, 260);
        PositionCondition = ImGuiCond.FirstUseEver;
        Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
    }

    public override bool DrawConditions() => plugin.Configuration.Timers.Count > 0 && Timers.OnScreen(plugin.Configuration.Timers, DateTime.UtcNow).Count > 0;

    public override void PreDraw() => IsOpen = true;

    public override void Draw()
    {
        var cfg = plugin.Configuration;
        var now = DateTime.UtcNow;
        foreach (var timer in Timers.OnScreen(cfg.Timers, now).ToArray())
        {
            var left = (timer.Ends - now).TotalSeconds;
            ImGui.PushID(timer.Name);
            ImGui.TextColored(left <= 0 ? Ui.Amber : left <= 10 ? Ui.Teal : Ui.Grey, left <= 0 ? "Done" : Timers.Say(left));
            ImGui.SameLine();
            ImGui.TextUnformatted(timer.Name);
            if (ImGui.BeginPopupContextItem("##timer"))
            {
                if (ImGui.Selectable("Stop")) { Timers.End(cfg.Timers, timer.Name); cfg.Save(); }
                if (ImGui.Selectable("Hide")) { timer.Show = false; cfg.Save(); }
                ImGui.EndPopup();
            }
            ImGui.PopID();
        }
    }
}
