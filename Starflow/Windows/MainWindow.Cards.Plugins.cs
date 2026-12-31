using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the cards that read or drive other plugins, and their searchable pickers.
public sealed partial class MainWindow
{
    private const int PickRows = 300;
    private string pickSearch = string.Empty;

    private bool EditPluginCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Plugin: EditPluginState(cfg, card); return true;
            case CardType.PluginSet: EditPluginSet(cfg, card); return true;
            case CardType.PluginControl: EditControl(cfg, card); return true;
            case CardType.PluginRead: EditPluginRead(cfg, card); return true;
            case CardType.PluginSetting: EditPluginSetting(cfg, card); return true;
            case CardType.PluginLive: EditPluginLive(cfg, card); return true;
            case CardType.PluginEvent: EditPluginEvent(cfg, card); return true;
            case CardType.InfoBar: EditInfoBar(cfg, card); return true;
            case CardType.PluginWindow: EditPluginWindow(cfg, card); return true;
            case CardType.PluginCall: EditPluginCall(cfg, card, here); return true;
        }
        return false;
    }

    private void EditPluginState(Configuration cfg, Card card)
    {
        Text(cfg, "Plugin", v => card.Value = v, card.Value, "name or internal name");
        PickPlugin(cfg, "state", v => card.Value = v);
        Choice(cfg, "Is", PluginStates.Keys, PluginStates.Names, v => card.Option = v, card.Option);
    }

    private void EditPluginSet(Configuration cfg, Card card)
    {
        Text(cfg, "Plugin", v => card.Value = v, card.Value, "name or internal name");
        PickPlugin(cfg, "set", v => card.Value = v);
        Flag(cfg, card, "Enable##plugin", "Enables the plugin.", "Disables the plugin.");
        var keep = card.Permanent;
        if (ImGui.Checkbox("Remember", ref keep)) { card.Permanent = keep; cfg.Save(); }
        ImGui.TextDisabled(keep ? "Saved in the plugin's collection." : "Temporary. Resets when the game restarts.");
        ImGui.TextWrapped("If a plugin is in more than one collection, switch the collection instead.");
    }

    private void EditControl(Configuration cfg, Card card)
    {
        Choice(cfg, "Control", Bridges.ControlKeys, Bridges.ControlNames, v => card.Option = v, card.Option);
        if (card.Option is Bridges.OpenMain or Bridges.OpenConfig)
        {
            Text(cfg, "Plugin", v => card.Value = v, card.Value, "name or internal name");
            PickPlugin(cfg, "open", v => card.Value = v, p => card.Option == Bridges.OpenMain ? p.HasMain : p.HasConfig);
            return;
        }
        switch (card.Option)
        {
            case Bridges.YesAlreadyPause:
                Seconds(cfg, "Pause For", card.Number <= 0 ? 10 : card.Number, 1, 600, v => card.Number = (int)v);
                ImGui.TextDisabled("YesAlready turns itself back on after this.");
                return;
            case Bridges.YesAlreadyRest or Bridges.PandoraRest:
                Text(cfg, "Feature", v => card.Value = v, card.Value, "the feature name as the plugin lists it");
                if (card.Option == Bridges.PandoraRest) Pick(cfg, "Features", Bridges.PandoraFeatures(), v => card.Value = v);
                Seconds(cfg, "Pause For", card.Number <= 0 ? 10 : card.Number, 1, 600, v => card.Number = (int)v);
                ImGui.TextDisabled("The plugin turns the feature back on after this. The rest of it keeps working.");
                return;
            case Bridges.YesAlreadyFeature:
                Text(cfg, "Feature", v => card.Value = v, card.Value, "the feature name as YesAlready lists it");
                break;
            case Bridges.OrchestrionSong:
            {
                var songs = Bridges.OrchestrionSongs();
                ImGui.TextUnformatted(card.Number > 0 ? card.Value : "No song picked yet.");
                if (songs.Count == 0) ImGui.TextDisabled("Songs show here while Orchestrion is on.");
                Pick(cfg, "Songs", songs.ConvertAll(s => $"{s.Name}  ({s.Id})"), picked =>
                {
                    var song = songs.Find(s => $"{s.Name}  ({s.Id})" == picked);
                    (card.Value, card.Number) = (song.Name, song.Id);
                });
                if (ImGui.SmallButton("Refresh")) Bridges.OrchestrionSongs(true);
                ImGui.TextDisabled("The game's own music comes back when the flow stops, unless the card is set to keep.");
                return;
            }
            case Bridges.CustomizeProfile:
                Text(cfg, "Profile", v => card.Value = v, card.Value, "the profile name as Customize+ lists it");
                Pick(cfg, "Profiles", Bridges.CustomizeProfiles(), v => card.Value = v);
                if (ImGui.SmallButton("Refresh")) Bridges.CustomizeProfiles(true);
                break;
            case Bridges.PandoraFeature:
                Text(cfg, "Feature", v => card.Value = v, card.Value, "the feature name as Pandora's Box lists it");
                Pick(cfg, "Features", Bridges.PandoraFeatures(), v => card.Value = v);
                break;
        }
        Flag(cfg, card, "Turn on##control", "Turns it on.", "Turns it off.");
        ImGui.TextDisabled("Put back when the flow stops, unless the card is set to keep.");
    }

    private void EditPluginRead(Configuration cfg, Card card)
    {
        var popular = PopularPicks.Find(null, IsShared);
        if (popular.Count > 0) Pick(cfg, "Popular", popular.ConvertAll(p => p.Label), label => PopularPicks.Use(card, popular.Find(p => p.Label == label)!));
        else ImGui.TextDisabled("Popular picks show here for plugins you have.");
        PickShared(cfg, "read", e => e.Kind == IpcKind.Function, e =>
        {
            card.Value = e.Name;
            card.Extra = Defaults(e);
            card.Option = string.Empty;
            card.Part = null;
        });
        var entry = Bridges.Shared.Find(card.Value);
        if (card.Value.Length > 0) ImGui.TextWrapped(card.Value + (entry is null ? string.Empty : "  " + entry.Signature));
        if (entry is not null)
        {
            ArgFields(cfg, card, entry);
            if (!entry.Reads) Trust(cfg, entry);
            EditPart(cfg, card);
            WhenItChanges(cfg, card);
            Compare(cfg, card, string.IsNullOrWhiteSpace(card.Part) ? entry.Returns : null);
        }
        else
        {
            Compare(cfg, card, null);
        }
        ImGui.TextDisabled("Asked about once a second. No answer counts as false, even with Not.");
    }

    private void EditPluginSetting(Configuration cfg, Card card)
    {
        Text(cfg, "Plugin", v => card.Value = v, card.Value, "internal name");
        PickPlugin(cfg, "setting", v => { card.Value = v; card.Extra = string.Empty; });
        // Files are kept under the internal name. A display name typed by hand is swapped for it.
        if (Bridges.FindPlugin(card.Value) is { } plugin && plugin.InternalName != card.Value.Trim() && plugin.Name.Equals(card.Value.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            card.Value = plugin.InternalName;
            cfg.Save();
        }
        Text(cfg, "Setting", v => card.Extra = v, card.Extra, "General/Enabled");
        PickSetting(cfg, card);
        WhenItChanges(cfg, card);
        Compare(cfg, card, null);
        if (Bridges.Settings.Read(card.Value, card.Extra) is { Length: > 0 and <= 80 } now && Ui.Current(now, id: "setting")) { card.Option = "=" + now; cfg.Save(); }
        ImGui.TextDisabled("Shows what the plugin last saved. Starflow only reads it.");
        ImGui.TextDisabled("Passwords, tokens, and webhook links are left out.");
    }

    // The one piece of a function's answer to use, when it gives several.
    private void EditPart(Configuration cfg, Card card)
    {
        Text(cfg, "Part", v => card.Part = string.IsNullOrWhiteSpace(v) ? null : v.Trim(), card.Part ?? string.Empty, "blank for the whole answer");
        Tip("For an answer that holds several things, such as a list. 0 is the first one, and 0/Name is the name on it.");
        Picker("Parts...", "part", 520, search =>
        {
            if (parts.Count == 0) ImGui.TextDisabled("The answer is one value now, or the plugin didn't answer.");
            return PickValue(parts, search, path => { card.Part = path; cfg.Save(); });
        }, () => parts = Bridges.PartsOf(card));
    }

    private List<KeyValuePair<string, string>> parts = [];

    private void EditPluginLive(Configuration cfg, Card card)
    {
        Text(cfg, "Plugin", v => card.Value = v, card.Value, "internal name");
        PickPlugin(cfg, "live", v => { card.Value = v; card.Extra = string.Empty; }, p => p.Loaded);
        Text(cfg, "Value", v => card.Extra = v, card.Extra, "Config/Enabled");
        if (Bridges.FindPlugin(card.Value) is { Loaded: true } plugin)
        {
            Picker("Live values...", "live-value", 560, search =>
            {
                if (Bridges.LiveOf(plugin) is not { } list) { ImGui.TextDisabled("Reading..."); return false; }
                if (list.Values.Count == 0) ImGui.TextDisabled("Nothing here can be read.");
                return PickValue(list.Values, search, path => { card.Extra = path; cfg.Save(); });
            }, () => Bridges.ReadLive(plugin));
        }
        WhenItChanges(cfg, card);
        Compare(cfg, card, null);
        if (Bridges.LiveText(card.Value, card.Extra) is { Length: > 0 and <= 80 } now && Ui.Current(now, id: "live")) { card.Option = "=" + now; cfg.Save(); }
        ImGui.TextWrapped("Read from inside the running plugin, for one that shares nothing. Starflow only looks. An update to that plugin can rename a value, and then this card counts as false and says so.");
        ImGui.TextDisabled("Passwords, tokens, and webhook links are left out.");
    }

    // Rows of a name and what it is now. True when one was picked.
    private static bool PickValue(IReadOnlyList<KeyValuePair<string, string>> list, string search, Action<string> set)
    {
        var rows = 0;
        foreach (var (path, value) in list)
        {
            if (!Hit(search, path, value)) continue;
            if (rows++ > PickRows) { ImGui.TextDisabled("More. Type to narrow it down."); break; }
            if (ImGui.Selectable($"{path}##{rows}")) { set(path); return true; }
            ImGui.SameLine(360);
            ImGui.TextDisabled(value.Length == 0 ? "(blank)" : Short(value.Replace('\n', ' ')));
        }
        return false;
    }

    private void EditPluginEvent(Configuration cfg, Card card)
    {
        PickShared(cfg, "event", e => e.Kind == IpcKind.Event, e => { card.Value = e.Name; card.Option = card.Extra = string.Empty; });
        ImGui.SameLine();
        if (ImGui.Button("Watch...")) plugin.OpenWatch();
        Tip("Not sure which one? Watch what plugins announce while you use them, then pick from what you saw.");
        if (card.Value.Length > 0)
        {
            var entry = Bridges.Shared.Find(card.Value, true);
            ImGui.TextWrapped(card.Value + (entry is { Known: true } ? "  " + entry.Signature : string.Empty));
            ImGui.TextDisabled(Bridges.Events.Listening(card.Value) ? "Listening." : "Not listening yet. It starts within a few seconds when the plugin is on.");
            PluginsWindow.NameBox(cfg, card.Value);
            EditPieces(cfg, card, entry, Bridges.Events.Last(card.Value));
        }
        Text(cfg, "Saying", v => card.Option = v, card.Option, "blank for anything, a word, or /regex/");
        Tip("Looks in all of it at once.");
        StaysTrue(cfg, card, 5);
        ImGui.TextDisabled("In Do cards, {event} is all of it. A player's name in it also works as {who}.");
    }

    // One box for each piece of data. Blank takes anything.
    private static void EditPieces(Configuration cfg, Card card, IpcEntry? entry, PluginHeard? heard)
    {
        var count = Math.Clamp(Math.Max(entry?.Args.Length ?? 0, heard?.Pieces.Length ?? 0), 0, IpcEntry.ListenMax);
        if (count == 0) return;
        var want = PluginValue.SplitArgs(card.Extra, count);
        for (var i = 0; i < count; i++)
        {
            var at = i;
            void Set(string value) { want[at] = value; card.Extra = Array.TrueForAll(want, string.IsNullOrWhiteSpace) ? string.Empty : PluginValue.JoinArgs(want); }
            Text(cfg, $"{EventNames.Piece(card.Value, i)}##piece{i}", Set, want[i], "anything");
            Tip($"On, off, a number like >=4, =exact, or a word. In Do cards this piece is {{event{i + 1}}}.");
            if (heard is null || i >= heard.Pieces.Length || heard.Pieces[i].Length > 80 || !Ui.Current(heard.Pieces[i], id: "piece" + i)) continue;
            Set("=" + heard.Pieces[i]);
            cfg.Save();
        }
    }

    private void EditInfoBar(Configuration cfg, Card card)
    {
        Text(cfg, "Entry", v => card.Value = v, card.Value, "pick one below");
        var now = Bridges.InfoBarNow();
        Picker("Showing Now...", "bar", 420, search =>
        {
            if (now.Count == 0) ImGui.TextDisabled("Nothing shows in the info bar right now.");
            foreach (var (name, text) in now)
            {
                if (!Hit(search, name, text)) continue;
                if (ImGui.Selectable($"{name}##{name}")) { card.Value = name; cfg.Save(); return true; }
                ImGui.SameLine(200);
                ImGui.TextDisabled(Short(text));
            }
            return false;
        });
        WhenItChanges(cfg, card);
        MatchText(cfg, "Says", v => card.Option = v, card.Option, "blank for anything, a word, =exact, >=4, /regex/");
        if (now.TryGetValue(card.Value.Trim(), out var says) && Ui.Current(says, id: "bar")) { card.Option = "=" + says; cfg.Save(); }
        ImGui.TextDisabled("In Do cards, {event} is what it says.");
    }

    private void EditPluginWindow(Configuration cfg, Card card)
    {
        Text(cfg, "Window", v => card.Value = v, card.Value, "part of its title");
        Picker("Open Now...", "windows", 420, search =>
        {
            var open = PluginWindows.Open();
            if (open.Count == 0) ImGui.TextDisabled("Looking...");
            foreach (var name in open)
            {
                if (!Hit(search, name)) continue;
                if (ImGui.Selectable(name.Split("##", 2)[0] + "##" + name)) { card.Value = PluginWindowNames.Stable(name); cfg.Save(); return true; }
            }
            return false;
        });
        ImGui.TextWrapped("True while it is open. To do something when it closes, put it in After.");
    }

    // For answers, settings, and the info bar: true for a while after it is different, whatever it is now.
    private static void WhenItChanges(Configuration cfg, Card card)
    {
        var changes = card.Detail == PluginWhenCards.Changed;
        if (ImGui.Checkbox("When It Changes", ref changes)) { card.Detail = changes ? PluginWhenCards.Changed : string.Empty; if (changes) card.Option = string.Empty; cfg.Save(); }
        Tip("On, this is true for a few seconds after it is different from before. The box below can say what it has to change to.");
        if (changes) StaysTrue(cfg, card, 5);
    }

    private void EditPluginCall(Configuration cfg, Card card, World here)
    {
        PickShared(cfg, "call", e => e.Kind != IpcKind.Event && (e.Kind == IpcKind.Action || !e.Reads), e =>
        {
            card.Value = e.Name;
            card.Extra = Defaults(e);
            card.Option = Bridges.Shared.Getter(e)?.Name ?? string.Empty;
        });
        if (card.Value.Length == 0)
        {
            ImGui.TextDisabled("Nothing listed for a plugin? Use its slash command on a Command card.");
            return;
        }
        var entry = Bridges.Shared.Find(card.Value);
        ImGui.TextWrapped(card.Value + (entry is null ? string.Empty : "  " + entry.Signature));
        if (entry is null)
        {
            Ui.Wrapped(Amber, Bridges.NotShared(card.Value));
            if (card.Extra.Length > 0) ImGui.TextDisabled("With: " + card.Extra.Replace("\n", ", "));
            return;
        }
        if (!entry.Callable) { Ui.Wrapped(Red, entry.WhyNot); return; }
        ArgFields(cfg, card, entry);
        if (entry.Args.Length > 0) TokenHint(card.Extra, here);
        if (Bridges.Shared.Getter(entry) is { } getter)
        {
            var back = card.Option.Length > 0;
            if (ImGui.Checkbox("Put the Old Value Back on Stop", ref back)) { card.Option = back ? getter.Name : string.Empty; cfg.Save(); }
            ImGui.TextDisabled($"Reads {getter.Short} first.");
        }
        else
        {
            ImGui.TextDisabled("This is not put back by itself. Add the opposite card to After to undo it.");
        }
        if (Catalog.IsCombatPlugin(card.Value))
            Ui.Wrapped(Amber, "A combat plugin. Flows that react to combat, people, or places can't use it.");
        ImGui.TextDisabled("Check the plugin's own guide if the name isn't clear.");
    }

    // ---------- shared pieces ----------

    private static bool IsShared(string function) => Bridges.Shared.Find(function) is not null;

    private static void PluginNote(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var plugin = Bridges.FindPlugin(name);
        if (plugin is { Loaded: true }) return;
        Ui.Wrapped(Amber, $"{name} is {(plugin is null ? "not installed" : "off")}. This card does nothing until it is on.");
    }

    private static string Defaults(IpcEntry entry) => PluginValue.JoinArgs(entry.Args.Select(a =>
        a.Choices is { Count: > 0 } ? a.Choices.Keys.First() : a.TypeName.TrimEnd('?') switch { "on/off" => "on", "number" or "decimal" => "0", _ => string.Empty }));

    private static readonly string[] OnOff = ["on", "off"];

    private static void ArgFields(Configuration cfg, Card card, IpcEntry entry)
    {
        var args = PluginValue.SplitArgs(card.Extra, entry.Args.Length);
        for (var i = 0; i < args.Length; i++)
        {
            var at = i;
            var arg = entry.Args[i];
            void Set(string value)
            {
                args[at] = value;
                card.Extra = PluginValue.JoinArgs(args);
            }
            var label = $"{arg.Name}##arg{i}";
            if (!arg.Typeable) Ui.Wrapped(Red, entry.WhyNot);
            else if (arg.Choices is { Count: > 0 }) Combo(cfg, label, [.. arg.Choices.Keys], Set, args[i]);
            else if (arg.TypeName == "on/off" && !args[i].Contains('{')) Combo(cfg, label, OnOff, Set, args[i]);
            else Text(cfg, label, Set, args[i], arg.TypeName.EndsWith('?') ? arg.TypeName.TrimEnd('?') + ", or blank" : arg.TypeName);
        }
    }

    private static void Compare(Configuration cfg, Card card, IpcArg? returns)
    {
        if (card.Detail == PluginWhenCards.Changed)
        {
            MatchText(cfg, "To", v => card.Option = v, card.Option, "blank for anything, on, off, >=4, =exact, a word");
            return;
        }
        if (returns?.TypeName.TrimEnd('?') == "on/off")
        {
            Combo(cfg, "Is", OnOff, v => card.Option = v, card.Option.Length == 0 ? "on" : card.Option);
            return;
        }
        MatchText(cfg, "Is", v => card.Option = v, card.Option, "blank for on, off, >=4, 1-4, =exact, a word, /regex/");
        if (returns?.Choices is { Count: > 0 } choices) Pick(cfg, "Values", choices.Keys.ToList(), v => card.Option = "=" + v);
    }

    private static void Trust(Configuration cfg, IpcEntry entry)
    {
        Ui.Wrapped(Amber, "This function may do something, not only read. Starflow asks it about once a second, so it could happen over and over.");
        var trusted = cfg.TrustedReads.Contains(entry.Name);
        if (!ImGui.Checkbox("I Know This Only Reads", ref trusted)) return;
        if (trusted) cfg.TrustedReads.Add(entry.Name); else cfg.TrustedReads.Remove(entry.Name);
        Bridges.Forget();
        cfg.Save();
    }

    // A button that opens a list with a search box. Draw gets the search text and returns true when something was picked.
    private void Picker(string label, string id, float width, Func<string, bool> draw, Action? opened = null)
    {
        if (ImGui.Button($"{label}##{id}")) { pickSearch = string.Empty; ImGui.OpenPopup("find:" + id); opened?.Invoke(); }
        if (!ImGui.BeginPopup("find:" + id)) return;
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(width);
        ImGui.InputTextWithHint("##find", "Search", ref pickSearch, 60);
        ImGui.BeginChild("rows", new Vector2(width, 360), false);
        var done = draw(pickSearch.Trim());
        ImGui.EndChild();
        if (done) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }

    private static bool Hit(string search, params string[] texts) => search.Length == 0
        || search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => texts.Any(t => t.Contains(w, StringComparison.OrdinalIgnoreCase)));

    private void PickPlugin(Configuration cfg, string id, Action<string> set, Func<PluginInfo, bool>? only = null) =>
        Picker("Installed...", "plugin" + id, 380, search =>
        {
            foreach (var plugin in Bridges.Plugins())
            {
                if ((only is not null && !only(plugin)) || !Hit(search, plugin.Name, plugin.InternalName)) continue;
                Ui.Dot(plugin.Loaded, plugin.Loaded ? Green : Ui.Grey);
                ImGui.SameLine();
                if (ImGui.Selectable($"{plugin.Name}##{plugin.InternalName}")) { set(plugin.InternalName); cfg.Save(); return true; }
                ImGui.SameLine(240);
                ImGui.TextDisabled(plugin.Line());
            }
            return false;
        }, Bridges.Refresh);

    private static void ReadAgain()
    {
        Bridges.Refresh();
        Bridges.ReadShapes();
    }

    private void PickShared(Configuration cfg, string id, Func<IpcEntry, bool> only, Action<IpcEntry> set)
    {
        if (!Bridges.Shared.Available) Ui.Wrapped(Amber, "Shared functions can't be read in this version of Dalamud.");
        Picker(id == "event" ? "Events..." : "Functions...", "shared" + id, 520, search =>
        {
            var groups = Bridges.Shared.All().Where(only)
                .Select(e => (Entry: e, Owner: Bridges.OwnerOf(e)?.Name ?? IpcNames.Prefix(e.Name)))
                .Where(e => Hit(search, e.Entry.Name, e.Owner, EventNames.Named(e.Entry.Name) ?? string.Empty))
                .GroupBy(e => e.Owner, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ToList();
            if (groups.Count == 0) ImGui.TextDisabled(search.Length > 0 ? "Nothing matches." : "Nothing shared right now.");
            var rows = 0;
            foreach (var group in groups)
            {
                Heading(group.Key);
                foreach (var (entry, _) in group)
                {
                    if (rows++ > PickRows) { ImGui.TextDisabled("More. Type to narrow it down."); return false; }
                    var usable = entry.Kind == IpcKind.Event ? entry.Listenable : entry.Callable;
                    if (!usable) ImGui.BeginDisabled();
                    var picked = ImGui.Selectable($"{(entry.Kind == IpcKind.Event ? EventNames.Label(entry.Name) : entry.Short)}##{entry.Name}{entry.Kind}");
                    if (!usable) ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        ImGui.SetTooltip(entry.Name + "\n" + entry.Signature + (usable ? string.Empty : "\n" + (entry.WhyNot.Length > 0 ? entry.WhyNot : "Uses types only that plugin knows.")));
                    ImGui.SameLine(230);
                    ImGui.TextDisabled(entry.Signature);
                    if (!picked) continue;
                    set(entry);
                    cfg.Save();
                    return true;
                }
            }
            return false;
        }, ReadAgain);
    }

    private void PickSetting(Configuration cfg, Card card)
    {
        if (string.IsNullOrWhiteSpace(card.Value)) return;
        Picker("Saved settings...", "saved", 520, search =>
        {
            var list = Bridges.Settings.List(card.Value);
            if (list.Count == 0) ImGui.TextDisabled(Bridges.Settings.Loading(card.Value) ? "Reading..." : "No saved settings found for this plugin.");
            return PickValue(list, search, path => { card.Extra = path; cfg.Save(); });
        });
    }

    private static string NowPlugin(Card card) => card.Type switch
    {
        CardType.Plugin => string.IsNullOrWhiteSpace(card.Value) ? "pick a plugin" : Bridges.FindPlugin(card.Value) is { } plugin ? $"{plugin.Line()}, v{plugin.Version}" : "not installed",
        CardType.PluginRead => Bridges.Ask(card.Value, card.Extra, card.Part) is var answer && answer.Ok ? (answer.Text.Length == 0 ? "(blank)" : Short(answer.Text.Replace('\n', ' '))) : answer.Error,
        CardType.PluginSetting => Bridges.Settings.Read(card.Value, card.Extra) is { } value ? (value.Length == 0 ? "(blank)" : Short(value))
            : Bridges.Settings.Loading(card.Value) ? "reading..." : "no such setting",
        CardType.PluginLive => Bridges.LiveText(card.Value, card.Extra) is { } live ? (live.Length == 0 ? "(blank)" : Short(live))
            : Bridges.FindPlugin(card.Value) is not { Loaded: true } ? "that plugin isn't on" : "not there now; pick it again if the plugin was updated",
        CardType.PluginEvent => Bridges.Events.Last(card.Value) is { } heard ? $"last: {(heard.Text.Length == 0 ? "fired" : Short(heard.Text))} ({Timing.Say(Math.Floor(heard.AgeSec))} ago)" : "not heard yet",
        _ => string.Empty,
    };

    // The Plugins window adds cards to the flow that is open here.
    public FlowItem? OpenedFlow => plugin.Configuration.Flows.Find(f => f.Id == selectedId);

    public void AddMade(Card card)
    {
        if (OpenedFlow is not { } flow) return;
        flow.Cards.Add(card);
        selectedCard = card.Id;
        side = Side.Card;
        plugin.Configuration.Save();
        IsOpen = true;
    }

    // From what a plugin shared before. Its values are filled in on the card once it is on.
    public static Card MakeShared(Section section, Remembered was)
    {
        var card = Catalog.Make(section, was.Kind == IpcKind.Event ? CardType.PluginEvent : section is Section.When or Section.Until ? CardType.PluginRead : CardType.PluginCall);
        card.Value = was.Name;
        return card;
    }

    public static Card MakeShared(Section section, IpcEntry entry)
    {
        var type = entry.Kind == IpcKind.Event ? CardType.PluginEvent : section is Section.When or Section.Until ? CardType.PluginRead : CardType.PluginCall;
        var card = Catalog.Make(section, type);
        card.Value = entry.Name;
        if (type != CardType.PluginEvent) card.Extra = Defaults(entry);
        if (type == CardType.PluginCall) card.Option = Bridges.Shared.Getter(entry)?.Name ?? string.Empty;
        return card;
    }
}
