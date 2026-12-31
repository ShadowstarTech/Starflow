using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// What a running plugin holds right now, for one that shares nothing.
public sealed partial class PluginsWindow
{
    private bool onlyChanged;

    private void DrawLive(PluginInfo info, bool canAdd)
    {
        if (!info.Loaded) { ImGui.TextDisabled("It is off. There is nothing to read until it runs."); return; }
        ImGui.TextWrapped("What is inside the plugin right now. Read only, with passwords and tokens left out. An update to the plugin can rename these, so use Functions or Events when they have what you need.");
        ImGui.BeginDisabled(Bridges.LiveReading);
        if (ImGui.Button(Bridges.LiveOf(info) is null ? "Read Values" : "Read Again")) Bridges.ReadLive(info);
        ImGui.EndDisabled();
        if (Bridges.LiveReading) { ImGui.SameLine(); ImGui.TextDisabled("Reading..."); }
        if (Bridges.LiveOf(info) is not { } list) return;
        if (list.Again)
        {
            ImGui.SameLine();
            ImGui.Checkbox($"Only What Changed ({list.Changed.Count})", ref onlyChanged);
        }
        Ui.Tip("To find the right one: read, change something in the plugin, then press Read Again.");
        if (list.Values.Count == 0) ImGui.TextDisabled("Nothing here can be read.");
        var rows = 0;
        foreach (var (path, value) in list.Values)
        {
            var changed = list.Changed.Contains(path);
            if ((list.Again && onlyChanged && !changed) || (!Has(path, find) && !Has(value, find))) continue;
            if (rows++ >= RowsMax) { ImGui.TextDisabled("More. Search to narrow it down."); break; }
            ImGui.PushID(rows);
            Add(canAdd, Section.When, "+ When", CardType.PluginLive, c => Setting(c, info.InternalName, path, value));
            ImGui.SameLine();
            ToScreen(path.Split('/', ':')[^1], $"{{{Tokens.Live}{info.InternalName}/{path}}}");
            ImGui.SameLine();
            ImGui.TextUnformatted(path);
            ImGui.SameLine();
            var text = value.Replace('\n', ' ');
            text = "= " + (text.Length == 0 ? "(blank)" : text.Length > 60 ? text[..57] + "..." : text);
            if (changed) ImGui.TextColored(Ui.Green, text);
            else ImGui.TextDisabled(text);
            ImGui.PopID();
        }
    }

    // A status line on screen, next to the Quick Buttons.
    private void ToScreen(string name, string text)
    {
        if (!ImGui.SmallButton("+ Screen")) { Ui.Tip("Shows it in the Quick Buttons box on your screen."); return; }
        var cfg = plugin.Configuration;
        if (!QuickButtons.AddLine(cfg.Quick, name, text)) return;
        cfg.ShowQuick = true;
        cfg.Save();
    }
}
