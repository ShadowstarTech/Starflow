using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// Every installed plugin: on or off, what it shares, what it announces, its commands, and its saved settings.
// Each row can become a card on the flow that is open in the main window.
public sealed class PluginsWindow : Window
{
    private static readonly string[] Shows = ["All", "On", "Off", "Shares something"];
    private const int RowsMax = 400;

    private readonly MainWindow main;
    private readonly Plugin plugin;
    private readonly HashSet<string> asked = new(StringComparer.Ordinal);
    private string filter = string.Empty;
    private string find = string.Empty;
    private int show;
    private string picked = string.Empty;

    public PluginsWindow(Plugin plugin, MainWindow main) : base("Starflow Plugins###FlowPlugins")
    {
        this.plugin = plugin;
        this.main = main;
        Size = new Vector2(860, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(620, 360), MaximumSize = new Vector2(2400, 1800) };
    }

    // Stop asking plugins things when nobody is looking.
    public override void OnClose() => asked.Clear();

    public override void Draw()
    {
        var flow = main.OpenedFlow;
        if (flow is null) ImGui.TextDisabled("Open a flow in the main window to add cards from here.");
        else ImGui.TextDisabled($"Cards you add go to \"{flow.Name}\".");
        if (!Bridges.Shared.Available)
            Ui.Wrapped(Ui.Amber, "Dalamud's list of shared functions can't be read in this version. Plugin states, commands, and saved settings still work.");

        if (!ImGui.BeginTable("plugins", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV, ImGui.GetContentRegionAvail())) return;
        ImGui.TableSetupColumn("List", ImGuiTableColumnFlags.WidthFixed, 280);
        ImGui.TableSetupColumn("Plugin", ImGuiTableColumnFlags.WidthStretch, 1);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        if (ImGui.BeginChild("list", ImGui.GetContentRegionAvail(), false)) DrawList();
        ImGui.EndChild();
        ImGui.TableNextColumn();
        if (ImGui.BeginChild("detail", ImGui.GetContentRegionAvail(), false))
        {
            if (Bridges.FindPlugin(picked) is { } info) DrawPlugin(info, flow is not null);
            else ImGui.TextDisabled("Pick a plugin.");
        }
        ImGui.EndChild();
        ImGui.EndTable();
    }

    private void DrawList()
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Search plugins", ref filter, 60);
        ImGui.SetNextItemWidth(-1);
        Ui.Combo("##show", ref show, Shows, Shows.Length);
        var all = Bridges.Plugins();
        ImGui.TextDisabled($"{all.Count} installed, {all.Count(p => p.Loaded)} on");
        ImGui.Separator();
        var sharing = show == 3 ? Bridges.Shared.All().Select(Bridges.OwnerOf).OfType<PluginInfo>().Select(p => p.InternalName).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        foreach (var info in all)
        {
            if ((show == 1 && !info.Loaded) || (show == 2 && info.Loaded) || (sharing is not null && !sharing.Contains(info.InternalName))) continue;
            if (!Has(info.Name, filter) && !Has(info.InternalName, filter)) continue;
            Ui.Dot(info.Loaded, info.Outdated || info.Banned ? Ui.Red : info.Loaded ? Ui.Green : Ui.Grey);
            ImGui.SameLine();
            if (ImGui.Selectable($"{info.Name}##{info.InternalName}", info.Is(picked))) { picked = info.InternalName; find = string.Empty; asked.Clear(); }
            Ui.Tip($"{info.InternalName} v{info.Version}\n{info.Line()}");
        }

        var missing = plugin.Configuration.Flows.SelectMany(f => f.Cards.Where(c => !c.Off).SelectMany(Catalog.PluginsOf).Select(name => (name, f.Name)))
            .Where(p => Bridges.FindPlugin(p.name) is null).GroupBy(p => p.name, StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count == 0) return;
        ImGui.Spacing();
        ImGui.TextColored(Ui.Amber, "Used by your flows, not installed");
        foreach (var group in missing)
        {
            ImGui.BulletText(group.Key);
            Ui.Tip("In: " + string.Join(", ", group.Select(g => g.Item2).Distinct()));
        }
    }

    private void DrawPlugin(PluginInfo info, bool canAdd)
    {
        ImGui.TextColored(Ui.Teal, info.Name);
        ImGui.SameLine();
        ImGui.TextDisabled($"{info.InternalName}  v{info.Version}  {info.Line()}");
        if (info.HasMain && ImGui.SmallButton("Open")) Bridges.OpenWindow(info.InternalName, false, out _);
        if (info.HasMain) ImGui.SameLine();
        if (info.HasConfig && ImGui.SmallButton("Settings")) Bridges.OpenWindow(info.InternalName, true, out _);
        if (info.HasConfig) ImGui.SameLine();
        Add(canAdd, Section.When, "+ When it is on", CardType.Plugin, c => c.Value = info.InternalName);
        ImGui.SameLine();
        Add(canAdd, Section.When, "+ When it is off", CardType.Plugin, c => { c.Value = info.InternalName; c.Option = "off"; });
        ImGui.SameLine();
        Add(canAdd, Section.Do, info.Loaded ? "+ Do: turn off" : "+ Do: turn on", CardType.PluginSet, c => { c.Value = info.InternalName; c.Flag = !info.Loaded; });

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##find", "Search below", ref find, 60);
        if (!ImGui.BeginTabBar("shares")) return;
        var shared = Bridges.SharedBy(info).ToList();
        var functions = shared.Where(e => e.Kind != IpcKind.Event).ToList();
        var events = shared.Where(e => e.Kind == IpcKind.Event).ToList();
        var commands = Bridges.CommandsOf(info);
        if (ImGui.BeginTabItem($"Functions ({functions.Count})###functions"))
        {
            ImGui.TextDisabled(info.Loaded ? "What it shares. Ask shows the answer now." : "It is off, so it shares nothing right now.");
            foreach (var entry in functions.Where(e => Has(e.Name, find))) FunctionRow(entry, canAdd);
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem($"Events ({events.Count})###events"))
        {
            ImGui.TextDisabled("Things it announces that another plugin already listens to.");
            foreach (var entry in events.Where(e => Has(e.Name, find)))
            {
                ImGui.PushID(entry.Name);
                AddShared(canAdd && entry.Listenable, Section.When, entry);
                ImGui.SameLine();
                Named(entry);
                ImGui.PopID();
            }
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem($"Commands ({commands.Count})###commands"))
        {
            foreach (var (command, help) in commands.Where(c => Has(c.Command, find) || Has(c.Help, find)))
            {
                ImGui.PushID(command);
                Add(canAdd, Section.Do, "+ Do", CardType.Command, c => c.Value = command);
                ImGui.SameLine();
                ImGui.TextUnformatted(command);
                if (help.Length > 0) { ImGui.SameLine(); ImGui.TextWrapped(help); }
                ImGui.PopID();
            }
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Saved Settings###settings"))
        {
            DrawSettings(info, canAdd);
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private void FunctionRow(IpcEntry entry, bool canAdd)
    {
        ImGui.PushID(entry.Name + entry.Kind);
        if (entry.Kind == IpcKind.Function)
        {
            AddShared(canAdd && entry.Callable, Section.When, entry);
            ImGui.SameLine();
        }
        AddShared(canAdd && entry.Callable, Section.Do, entry);
        ImGui.SameLine();
        Named(entry);
        if (entry.Args.Length == 0 && Bridges.MayAsk(entry) && entry.Kind == IpcKind.Function)
        {
            ImGui.SameLine();
            if (asked.Contains(entry.Name))
            {
                var answer = Bridges.Ask(entry.Name, string.Empty);
                var text = answer.Ok ? (answer.Text.Length == 0 ? "(blank)" : answer.Text.Replace('\n', ' ')) : answer.Error;
                ImGui.TextColored(answer.Ok ? Ui.Green : Ui.Amber, "= " + (text.Length > 80 ? text[..77] + "..." : text));
            }
            else if (ImGui.SmallButton("Ask")) asked.Add(entry.Name);
        }
        ImGui.PopID();
    }

    private void DrawSettings(PluginInfo info, bool canAdd)
    {
        ImGui.TextDisabled("What it last saved. Read only. Passwords, tokens, and webhook links are left out.");
        var list = Bridges.Settings.List(info.InternalName);
        if (list.Count == 0) ImGui.TextDisabled(Bridges.Settings.Loading(info.InternalName) ? "Reading..." : "No saved settings found.");
        var rows = 0;
        foreach (var (path, value) in list)
        {
            if (!Has(path, find)) continue;
            if (rows++ >= RowsMax) { ImGui.TextDisabled("More. Search to narrow it down."); break; }
            ImGui.PushID(rows);
            Add(canAdd, Section.When, "+ When", CardType.PluginSetting, c =>
            {
                c.Value = info.InternalName;
                c.Extra = path;
                c.Option = value is "true" ? "on" : value is "false" ? "off" : value.Length is 0 or > 80 ? string.Empty : "=" + value;
            });
            ImGui.SameLine();
            ImGui.TextUnformatted(path);
            ImGui.SameLine();
            var text = value.Replace('\n', ' ');
            ImGui.TextDisabled("= " + (text.Length == 0 ? "(blank)" : text.Length > 60 ? text[..57] + "..." : text));
            ImGui.PopID();
        }
    }

    private static void Named(IpcEntry entry)
    {
        ImGui.TextUnformatted(entry.Short);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(entry.Name + (entry.WhyNot.Length > 0 ? "\n" + entry.WhyNot : string.Empty));
        ImGui.SameLine();
        ImGui.TextDisabled(entry.Signature);
    }

    private void AddShared(bool can, Section section, IpcEntry entry)
    {
        if (!can) ImGui.BeginDisabled();
        if (ImGui.SmallButton($"+ {section}")) main.AddMade(MainWindow.MakeShared(section, entry));
        if (!can) ImGui.EndDisabled();
    }

    private void Add(bool can, Section section, string label, string type, Action<Card> fill)
    {
        if (!can) ImGui.BeginDisabled();
        if (ImGui.SmallButton(label))
        {
            var card = Catalog.Make(section, type);
            fill(card);
            main.AddMade(card);
        }
        if (!can) ImGui.EndDisabled();
    }

    private static bool Has(string text, string find) => find.Trim().Length == 0 || text.Contains(find.Trim(), StringComparison.OrdinalIgnoreCase);
}
