using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

public sealed partial class MainWindow : Window
{
    private const string DragFlow = "FLOW_ITEM";
    private const string DragFolder = "FLOW_FOLDER";
    private static readonly Vector4 Green = Ui.Green;
    private static readonly Vector4 Teal = Ui.Teal;
    private static readonly Vector4 Amber = Ui.Amber;
    private static readonly Vector4 Red = Ui.Red;

    private readonly Plugin plugin;
    private string filter = string.Empty;
    private string newName = string.Empty;
    private string newFolder = string.Empty;
    private string? selectedId;
    private string? selectedCard;
    private string? dragId;
    private string? dragFolder;
    private string? menuFolder;
    private string renameText = string.Empty;
    private string subfolderText = string.Empty;
    private string? dryFor;
    // What the right side shows.
    private enum Side { Card, Import, Shared, Publish, Starter, Guide, Scene }
    private Side side;
    private int importKind;
    private string importText = string.Empty;
    private string importMsg = string.Empty;

    public MainWindow(Plugin plugin) : base($"Starflow v{Plugin.AppVersion}###FlowMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(820, 520),
            MaximumSize = new Vector2(3000, 2000),
        };
    }

    public void OpenFlow(string id)
    {
        selectedId = id;
        selectedCard = null;
        side = Side.Card;
        IsOpen = true;
    }

    public override void OnOpen() => SharedFlows.LookForNewer(plugin.Configuration);

    public override void Draw()
    {
        WindowName = $"Starflow v{Plugin.AppVersion}###FlowMain";
        var cfg = plugin.Configuration;
        Ui.Wrap = cfg.WrapColumns;
        files.Draw();
        NoteChanges(cfg);
        var enabled = cfg.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled)) { cfg.Enabled = enabled; cfg.Save(); }
        ImGui.SameLine();
        DrawUndo(cfg);
        ImGui.SameLine();
        SavedSign.Draw(cfg);
        ImGui.SameLine();
        var waiting = plugin.Engine.Waiting;
        if (waiting > 0) ImGui.PushStyleColor(ImGuiCol.Text, Amber);
        if (ImGui.Button(waiting > 0 ? $"Prompts ({waiting})###ask" : "Prompts###ask")) plugin.OpenAsk();
        if (waiting > 0) ImGui.PopStyleColor();
        Ui.Tip("Flows in Prompt mode, and cards that want a yes, wait here.");
        ImGui.SameLine();
        if (ImGui.Button("Settings")) plugin.ToggleConfig();
        ImGui.SameLine();
        if (ImGui.Button("Plugins")) plugin.TogglePlugins();
        Ui.Tip("See your installed plugins and add them as cards.");
        ImGui.SameLine();
        if (ImGui.Button("Values")) plugin.OpenValues();
        Ui.Tip("What your flows have saved for later.");
        ImGui.SameLine();
        if (ImGui.Button("Venue")) plugin.OpenVenue(string.Empty);
        Ui.Tip("Opening hours, a door count, your regulars, and a set list.");
        ImGui.SameLine();
        if (ImGui.Button("Activity")) plugin.OpenActivity(null);
        Ui.Tip("What your flows did, deleted flows, backups, and a self-check.");
        ImGui.SameLine();
        if (ImGui.Button("Help")) plugin.ToggleHelp();
        ImGui.SameLine();
        ImGui.TextDisabled(plugin.IsPaused ? "Paused" : plugin.Engine.Last.Line());
        ImGui.Separator();

        // Three columns. Drag the borders between them to resize.
        var flags = ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV;
        if (!ImGui.BeginTable("layout", 3, flags, ImGui.GetContentRegionAvail())) return;
        ImGui.TableSetupColumn("Flows", ImGuiTableColumnFlags.WidthFixed, 260);
        ImGui.TableSetupColumn("Flow", ImGuiTableColumnFlags.WidthStretch, 1);
        ImGui.TableSetupColumn("Card", ImGuiTableColumnFlags.WidthFixed, 400);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        if (ImGui.BeginChild("list", ImGui.GetContentRegionAvail(), false))
        {
            if (Ui.Wrap) ImGui.PushTextWrapPos(0);
            DrawList(cfg);
            if (Ui.Wrap) ImGui.PopTextWrapPos();
        }
        ImGui.EndChild();
        ImGui.TableNextColumn();
        // Wrap on: text wraps at the column edge and rows flow onto new lines. Off: one line, sideways scroll bar.
        var wrap = cfg.WrapColumns;
        Ui.Wrap = wrap;
        var childFlags = wrap ? ImGuiWindowFlags.None : ImGuiWindowFlags.HorizontalScrollbar;
        if (ImGui.BeginChild("graph", ImGui.GetContentRegionAvail(), false, childFlags))
        {
            if (wrap) ImGui.PushTextWrapPos(0);
            DrawGraph(cfg);
            if (wrap) ImGui.PopTextWrapPos();
        }
        ImGui.EndChild();
        ImGui.TableNextColumn();
        if (ImGui.BeginChild("card", ImGui.GetContentRegionAvail(), false, childFlags))
        {
            if (wrap) ImGui.PushTextWrapPos(0);
            DrawInspector(cfg);
            if (wrap) ImGui.PopTextWrapPos();
        }
        ImGui.EndChild();
        ImGui.EndTable();
    }

    // SameLine that wraps when the column is too narrow for the next item, if wrapping is on.
    private static void Next(float width) => Ui.Next(width);

    private static void NextButton(string label) => Ui.Next(Ui.ButtonWidth(label));
}
