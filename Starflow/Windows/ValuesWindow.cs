using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// The values flows have saved, to look at, change, and clear.
public sealed class ValuesWindow : Window
{
    private readonly Plugin plugin;
    private string search = string.Empty;
    private string newName = string.Empty;
    private string newValue = string.Empty;
    private bool newShared;

    public ValuesWindow(Plugin plugin) : base("Starflow Saved Values###FlowValues")
    {
        this.plugin = plugin;
        Size = new Vector2(640, 380);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(460, 220), MaximumSize = new Vector2(2000, 2000) };
    }

    public override void Draw()
    {
        var cfg = plugin.Configuration;
        var here = plugin.Engine.Last.CharacterKey;
        ImGui.TextWrapped("Flows save these with a Set Value card, and use them as {v:name} in any text or with a Saved Value card. They stay on this PC, through logging out and closing the game.");
        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##search", "Search", ref search, 60);
        ImGui.Separator();

        if (cfg.Saved.Count == 0) ImGui.TextDisabled("Nothing saved yet.");
        Table(cfg, "This Character", cfg.Saved.Where(v => v.Who.Length > 0 && v.Who.Equals(here, StringComparison.OrdinalIgnoreCase)));
        Table(cfg, "Every Character", cfg.Saved.Where(v => v.Who.Length == 0));
        foreach (var other in cfg.Saved.Where(v => v.Who.Length > 0 && !v.Who.Equals(here, StringComparison.OrdinalIgnoreCase)).GroupBy(v => v.Who).OrderBy(g => g.Key).ToList())
        {
            if (ImGui.CollapsingHeader(other.Key)) Table(cfg, string.Empty, other);
        }

        ImGui.Separator();
        ImGui.TextDisabled("Add one yourself");
        ImGui.SetNextItemWidth(130);
        ImGui.InputTextWithHint("##name", "name", ref newName, 40);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##value", "value", ref newValue, 240);
        ImGui.SameLine();
        ImGui.Checkbox("Every Character", ref newShared);
        ImGui.SameLine();
        var ready = SavedValues.Clean(newName).Length > 0 && (newShared || here.Length > 0);
        if (!ready) ImGui.BeginDisabled();
        if (ImGui.Button("Save"))
        {
            SavedValues.Set(cfg.Saved, newName, newValue, newShared ? string.Empty : here, string.Empty, DateTime.UtcNow);
            cfg.Save();
            newName = newValue = string.Empty;
        }
        if (!ready) ImGui.EndDisabled();
    }

    private void Table(Configuration cfg, string title, IEnumerable<SavedValue> values)
    {
        var rows = values.Where(v => search.Length == 0 || v.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || v.Value.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(v => v.Name, StringComparer.Ordinal).ToList();
        if (rows.Count == 0) return;
        if (title.Length > 0) ImGui.TextColored(Ui.Teal, title);
        if (!ImGui.BeginTable("values" + title + rows[0].Who, 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable)) return;
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthFixed, 130);
        ImGui.TableSetupColumn("Value", ImGuiTableColumnFlags.WidthStretch, 1);
        ImGui.TableSetupColumn("Saved", ImGuiTableColumnFlags.WidthFixed, 170);
        ImGui.TableSetupColumn("##x", ImGuiTableColumnFlags.WidthFixed, 24);
        foreach (var value in rows)
        {
            ImGui.PushID(value.Who + value.Name);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ImGui.Selectable(value.Name)) ImGui.SetClipboardText(SavedValues.Token(value.Name));
            Ui.Tip($"Click to copy {SavedValues.Token(value.Name)}");
            ImGui.TableNextColumn();
            // A savestate's words stand for something else, so changing only the words would do nothing.
            if (value.Data.Length > 0) ImGui.TextWrapped(value.Value.Length > 0 ? value.Value : "none on");
            else
            {
                var text = value.Value;
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputText("##text", ref text, 1000)) (value.Value, value.At, value.By) = (text, DateTime.UtcNow, string.Empty);
                if (ImGui.IsItemDeactivatedAfterEdit()) cfg.Save();
            }
            ImGui.TableNextColumn();
            ImGui.TextDisabled($"{value.At.ToLocalTime():MMM d, HH:mm}");
            Ui.Tip(value.By.Length > 0 ? $"By {value.By}" : "By you");
            ImGui.TableNextColumn();
            if (ImGui.SmallButton("x")) { cfg.Saved.Remove(value); cfg.Save(); }
            Ui.Tip("Clears this value.");
            ImGui.PopID();
        }
        ImGui.EndTable();
    }
}
