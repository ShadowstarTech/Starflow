using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// Tells that came while you were away. Opens when you are back, if that is on in Settings.
public sealed class MissedWindow : Window
{
    private readonly Plugin plugin;

    public MissedWindow(Plugin plugin) : base("Missed Tells###FlowMissed")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(360, 140), MaximumSize = new Vector2(700, 600) };
    }

    // Called when you come back.
    public void Back()
    {
        var count = GameWatch.Moments.MissedTells;
        if (count == 0 || !plugin.Configuration.MissedBox) return;
        Alerts.Toast($"{count} tell{(count == 1 ? string.Empty : "s")} while you were away.");
        IsOpen = true;
    }

    public override void Draw()
    {
        var moments = GameWatch.Moments;
        if (moments.Missed.Count == 0) ImGui.TextDisabled("Nothing missed.");
        foreach (var (at, who, text) in moments.Missed)
        {
            ImGui.TextDisabled($"{at.ToLocalTime():HH:mm}");
            ImGui.SameLine();
            ImGui.TextColored(Ui.Teal, who);
            ImGui.SameLine();
            ImGui.TextWrapped(text);
        }
        ImGui.Spacing();
        if (ImGui.Button("Got It"))
        {
            moments.SeenMissed();
            IsOpen = false;
        }
        ImGui.SameLine();
        ImGui.TextDisabled("Only kept until you close this or send a tell.");
    }

    public override void OnClose() => GameWatch.Moments.SeenMissed();
}
