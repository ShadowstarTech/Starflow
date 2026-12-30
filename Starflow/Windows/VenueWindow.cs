using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

// Opening hours, tonight's door count, your regulars, and a set list. The Venue cards use these.
public sealed class VenueWindow : Window
{
    private readonly Plugin plugin;
    private string openTab = string.Empty;
    private string newRegular = string.Empty;
    private string newSong = string.Empty;

    public VenueWindow(Plugin plugin) : base("Starflow Venue###FlowVenue")
    {
        this.plugin = plugin;
        Size = new Vector2(560, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 240), MaximumSize = new Vector2(2000, 2000) };
    }

    public void Open(string tab)
    {
        openTab = tab;
        IsOpen = true;
    }

    public override void Draw()
    {
        var cfg = plugin.Configuration;
        if (!ImGui.BeginTabBar("venue")) return;
        Tab("Hours", () => Hours(cfg));
        Tab("Door Count", Door);
        Tab("Regulars", () => Known(cfg));
        Tab("Set List", () => Songs(cfg));
        ImGui.EndTabBar();
        openTab = string.Empty;
    }

    private void Tab(string name, Action draw)
    {
        if (!ImGui.BeginTabItem(name, openTab == name ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) return;
        draw();
        ImGui.EndTabItem();
    }

    private static void Hours(Configuration cfg)
    {
        ImGui.TextWrapped("Set your hours once, then use an Opening Hours card in any flow. They are in your local time. {opening} is the line below.");
        Ui.Wrapped(Ui.Teal, OpenHours.Say(cfg.Venue.Hours, DateTime.Now) is { Length: > 0 } line ? line : "No hours yet.");
        ImGui.Separator();
        foreach (var time in cfg.Venue.Hours.ToList())
        {
            ImGui.PushID(cfg.Venue.Hours.IndexOf(time));
            for (var d = 0; d < 7; d++)
            {
                var day = (DayOfWeek)d;
                var on = time.On(day);
                if (d > 0) ImGui.SameLine();
                if (ImGui.Checkbox(day.ToString()[..3], ref on)) { time.Set(day, on); cfg.Save(); }
            }
            var (from, to) = (time.From, time.To);
            var changed = MainWindow.Clock("From", ref from);
            ImGui.SameLine();
            changed |= MainWindow.Clock("Until", ref to);
            if (changed) { (time.From, time.To) = (from, to); cfg.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove")) { cfg.Venue.Hours.Remove(time); cfg.Save(); }
            if (to <= from) ImGui.TextDisabled("Runs past midnight, into the next morning.");
            ImGui.Separator();
            ImGui.PopID();
        }
        if (ImGui.Button("Add Hours")) { cfg.Venue.Hours.Add(new OpenTime()); cfg.Save(); }
    }

    private static void Door()
    {
        var door = VenueBook.Door;
        ImGui.TextWrapped("Counts while a flow with a Door Count card is on. Only numbers are kept, and they start over after four hours without counting or when the game closes.");
        ImGui.Separator();
        ImGui.TextUnformatted($"Came By Tonight: {door.Came}");
        ImGui.TextUnformatted($"Most at Once: {door.Most}");
        ImGui.TextUnformatted($"Here at the Last Look: {door.Inside}");
        if (ImGui.Button("Start Over")) door.Reset();
        ImGui.SameLine();
        if (ImGui.Button("Copy")) ImGui.SetClipboardText($"{door.Came} came by, {door.Most} at once.");
    }

    private void Known(Configuration cfg)
    {
        var all = cfg.Venue.Regulars;
        ImGui.TextWrapped("People you want to recognize. Notes stay on this PC. Pick Your Regulars on a Nearby Player, Greet Once, or Highlight a Player card, and use {regularnote} for the note.");
        ImGui.SetNextItemWidth(220);
        ImGui.InputTextWithHint("##newRegular", "First Last or First Last@World", ref newRegular, Regulars.NameMax);
        ImGui.SameLine();
        if (ImGui.Button("Add") && Regulars.Add(all, newRegular)) { newRegular = string.Empty; cfg.Save(); }
        ImGui.SameLine();
        var target = plugin.Engine.Last.People.Find(p => p.IsTarget);
        if (target is null) ImGui.BeginDisabled();
        if (ImGui.Button("Add Your Target") && Regulars.Add(all, target!.Key)) cfg.Save();
        if (target is null) ImGui.EndDisabled();
        ImGui.Separator();
        if (all.Count == 0) ImGui.TextDisabled("Nobody yet.");
        foreach (var one in all.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList())
        {
            ImGui.PushID(one.Name);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(one.Name);
            ImGui.SameLine(230);
            ImGui.SetNextItemWidth(-70);
            var note = one.Note;
            if (ImGui.InputTextWithHint("##note", "Likes the corner table", ref note, Regulars.NoteMax)) { one.Note = note; cfg.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove")) { all.Remove(one); cfg.Save(); }
            ImGui.PopID();
        }
    }

    private void Songs(Configuration cfg)
    {
        var list = cfg.Venue.Songs;
        ImGui.TextWrapped("The songs for tonight, in order. A small box with Next Song shows while the set is on, and /fl song next works in a macro. {song} and {nextsong} go in any text.");
        SongButtons(cfg);
        ImGui.Separator();
        ImGui.SetNextItemWidth(260);
        var enter = ImGui.InputTextWithHint("##newSong", "Song", ref newSong, SetList.NameMax, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if ((ImGui.Button("Add") || enter) && newSong.Trim().Length > 0) { list.Add(newSong); newSong = string.Empty; cfg.Save(); }
        ImGui.SameLine();
        if (ImGui.Button("Paste a List")) { list.Add(ImGui.GetClipboardText()); cfg.Save(); }
        Ui.Tip("One song on each line.");
        for (var i = 0; i < list.Songs.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.ArrowButton("up", ImGuiDir.Up)) { list.Move(i, -1); cfg.Save(); }
            ImGui.SameLine();
            if (ImGui.ArrowButton("down", ImGuiDir.Down)) { list.Move(i, 1); cfg.Save(); }
            ImGui.SameLine();
            var gone = ImGui.SmallButton("Remove");
            ImGui.SameLine();
            if (i == list.At) ImGui.TextColored(Ui.Green, $"{i + 1}. {list.Songs[i]}");
            else ImGui.TextUnformatted($"{i + 1}. {list.Songs[i]}");
            ImGui.PopID();
            if (!gone) continue;
            list.Remove(i--);
            cfg.Save();
        }
    }

    internal static void SongButtons(Configuration cfg)
    {
        var list = cfg.Venue.Songs;
        if (!list.On)
        {
            if (list.Songs.Count == 0) ImGui.BeginDisabled();
            if (ImGui.Button("Start the Set")) Step(SetList.Start);
            if (list.Songs.Count == 0) ImGui.EndDisabled();
            return;
        }
        ImGui.TextColored(Ui.Green, list.Song);
        ImGui.SameLine();
        ImGui.TextDisabled(list.After.Length > 0 ? "then " + list.After : "the last one");
        if (ImGui.Button("Back")) Step(SetList.Back);
        ImGui.SameLine();
        if (ImGui.Button(list.After.Length > 0 ? "Next Song" : "Finish")) Step(SetList.Next);
        ImGui.SameLine();
        if (ImGui.Button("End the Set")) Step(SetList.Stop);

        void Step(string what) { if (list.Step(what, DateTime.UtcNow)) cfg.Save(); }
    }
}

// The set list's own small box, there only while the set is on.
public sealed class SongWindow : Window
{
    private readonly Plugin plugin;

    public SongWindow(Plugin plugin) : base("Starflow Set List###FlowSongs")
    {
        this.plugin = plugin;
        IsOpen = true;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        Position = new Vector2(200, 320);
        PositionCondition = ImGuiCond.FirstUseEver;
        Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
    }

    public override bool DrawConditions() => plugin.Configuration.Venue.Songs.On && Plugin.ClientState.IsLoggedIn;

    public override void PreDraw() => IsOpen = true;

    public override void Draw() => VenueWindow.SongButtons(plugin.Configuration);
}
