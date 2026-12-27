using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The Watch and Find a Setting tabs. Both work between their buttons only, and stop when the window closes.
public sealed partial class PluginsWindow
{
    private static readonly WatchSource[] Sources = Enum.GetValues<WatchSource>();
    private static readonly string[] SourceNames = ["Plugin Events", "Info Bar", "Plugin Chat", "On-Screen Messages", "Plugin Windows"];
    private readonly bool[] sourceOn = [true, true, true, true, true];
    private readonly SettingFinder finder = new(Bridges.Settings);
    private bool toWatch;
    private string watchFind = string.Empty;
    private List<WatchLine> watchLines = [];
    private int watchSerial = -1;

    public void ShowWatch()
    {
        IsOpen = true;
        toWatch = true;
        BringToFront();
    }

    private void DrawWatch(bool canAdd)
    {
        ImGui.TextWrapped("Press Watch, then do something in another plugin or in the game. What gets announced shows up here, and + When makes a card that waits for it.");
        if (ImGui.Button(Bridges.Watching ? "Stop" : "Watch", new Vector2(90, 0)))
        {
            if (Bridges.Watching) Bridges.StopWatching();
            else Bridges.StartWatching();
        }
        ImGui.SameLine();
        if (ImGui.Button("Clear")) Bridges.Watched.Clear();
        ImGui.SameLine();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##watchFind", "Search", ref watchFind, 60);
        for (var i = 0; i < Sources.Length; i++)
        {
            if (i > 0) ImGui.SameLine();
            ImGui.Checkbox(SourceNames[i], ref sourceOn[i]);
        }
        if (Bridges.Watching)
        {
            ImGui.TextColored(Ui.Green, "Watching.");
            if (Bridges.Unheard > 0)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"{Bridges.Unheard} events can't be heard.");
                Ui.Tip("Starflow can't tell what these send, and listening the wrong way would break the plugin that sends them.");
            }
        }
        if (Bridges.Watched.Loud() is { Count: > 0 } loud) ImGui.TextDisabled("Left out because they say too much: " + string.Join(", ", loud.Select(IpcNames.Short)));
        if (watchSerial != Bridges.Watched.Serial) (watchSerial, watchLines) = (Bridges.Watched.Serial, Bridges.Watched.Lines());

        if (!ImGui.BeginTable("watched", 4, ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable, ImGui.GetContentRegionAvail())) return;
        ImGui.TableSetupColumn("Card", ImGuiTableColumnFlags.WidthFixed, 110);
        ImGui.TableSetupColumn("At", ImGuiTableColumnFlags.WidthFixed, 64);
        ImGui.TableSetupColumn("What", ImGuiTableColumnFlags.WidthStretch, 1);
        ImGui.TableSetupColumn("It Said", ImGuiTableColumnFlags.WidthStretch, 1.4f);
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();
        for (var i = watchLines.Count - 1; i >= 0; i--)
        {
            var line = watchLines[i];
            if (sourceOn[(int)line.Source] && (Has(line.Name, watchFind) || Has(line.Plugin, watchFind) || Has(What(line), watchFind) || line.Pieces.Any(p => Has(p, watchFind)))) WatchRow(line, i, canAdd);
        }
        ImGui.EndTable();
    }

    private void WatchRow(WatchLine line, int row, bool canAdd)
    {
        ImGui.PushID(row);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.BeginDisabled(!canAdd);
        if (ImGui.SmallButton("+ When")) main.AddMade(WatchLog.Make(line, Section.When));
        ImGui.EndDisabled();
        if (line.Source == WatchSource.Event)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Name")) ImGui.OpenPopup("name");
            Ui.Tip("Give this event a name of your own.");
            if (ImGui.BeginPopup("name"))
            {
                NameBox(plugin.Configuration, line.Name);
                ImGui.EndPopup();
            }
        }
        ImGui.TableNextColumn();
        ImGui.TextDisabled(line.At.ToString("HH:mm:ss"));
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(What(line) + (line.Times > 1 ? $"  x{line.Times}" : string.Empty));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(line.Source == WatchSource.Event ? $"{line.Plugin}\n{line.Name}" : SourceNames[(int)line.Source]);
        ImGui.TableNextColumn();
        for (var i = 0; i < line.Pieces.Length; i++)
        {
            if (line.Source == WatchSource.Event)
            {
                ImGui.TextDisabled(EventNames.Piece(line.Name, i) + ":");
                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{{event{i + 1}}} in a Do card");
                ImGui.SameLine();
            }
            ImGui.TextWrapped(line.Pieces[i].Length == 0 ? "(blank)" : line.Pieces[i]);
        }
        ImGui.PopID();
    }

    private static string What(WatchLine line) => line.Source switch
    {
        WatchSource.Event => EventNames.Named(line.Name) is { } plain ? plain : $"{line.Plugin}: {IpcNames.Short(line.Name)}",
        WatchSource.InfoBar => "Info Bar: " + line.Name,
        WatchSource.Chat => "Plugin Chat",
        WatchSource.Screen => HappenedCards.Name(HappenedCards.ScreenKeys, HappenedCards.ScreenNames, line.Name),
        _ => "Window: " + PluginWindowNames.Title(line.Name),
    };

    // Your own name for an event, wherever it shows.
    internal static void NameBox(Configuration cfg, string name)
    {
        var mine = cfg.EventNames.GetValueOrDefault(name) ?? string.Empty;
        ImGui.SetNextItemWidth(260);
        if (!ImGui.InputTextWithHint("My Name for It", EventNames.Find(name)?.Label ?? "Bell Is Done", ref mine, EventNames.NameMax)) return;
        if (mine.Trim().Length == 0) cfg.EventNames.Remove(name);
        else cfg.EventNames[name] = mine;
        cfg.Save();
    }

    private void DrawFinder(bool canAdd)
    {
        ImGui.TextWrapped("Not sure what a setting is called? Press Start, change it in the other plugin, then press Stop. Starflow lists what was saved differently.");
        switch (finder.Step)
        {
            case FindStep.Idle or FindStep.Done:
                if (ImGui.Button("Start", new Vector2(90, 0))) _ = finder.Start(Bridges.Plugins().Where(p => p.Loaded).Select(p => p.InternalName).ToList());
                break;
            case FindStep.Ready:
                if (ImGui.Button("Stop", new Vector2(90, 0))) _ = finder.Stop();
                ImGui.SameLine();
                ImGui.TextColored(Ui.Green, "Now change the setting.");
                return;
            default:
                ImGui.TextDisabled(finder.Step == FindStep.Reading ? "Reading saved settings..." : "Comparing...");
                return;
        }
        if (finder.Step != FindStep.Done) return;
        if (finder.Found.Count == 0) { ImGui.TextWrapped("Nothing was saved differently. Some plugins only save when you close their window, so close it before you press Stop."); return; }
        ImGui.TextDisabled("Read only, with passwords and tokens left out.");
        if (ImGui.BeginChild("found", ImGui.GetContentRegionAvail(), false))
        {
            var row = 0;
            foreach (var found in finder.Found)
            {
                ImGui.PushID(row++);
                Add(canAdd, Section.When, "+ When", CardType.PluginSetting, c => Setting(c, found.Plugin, found.Path, found.Now));
                ImGui.SameLine();
                ImGui.TextUnformatted($"{Bridges.FindPlugin(found.Plugin)?.Name ?? found.Plugin}: {found.Path}");
                ImGui.SameLine();
                ImGui.TextDisabled($"{Short(found.Was)} -> {Short(found.Now)}");
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
    }

    private static string Short(string text) => text.Length == 0 ? "(blank)" : text.Replace('\n', ' ') is var t && t.Length > 40 ? t[..37] + "..." : t;

    private static void Setting(Card card, string plugin, string path, string value)
    {
        card.Value = plugin;
        card.Extra = path;
        card.Option = value is "true" ? "on" : value is "false" ? "off" : value.Length is 0 or > 80 ? string.Empty : "=" + value;
    }
}
