using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Starflow.Windows;

namespace Starflow;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static IBuddyList BuddyList { get; private set; } = null!;
    [PluginService] internal static IDutyState Duty { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static INotificationManager Notifications { get; private set; } = null!;
    [PluginService] internal static IToastGui Toast { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static IUnlockState Unlocks { get; private set; } = null!;
    [PluginService] internal static INamePlateGui NamePlates { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IGameInventory GameInventory { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;

    public static readonly string AppVersion = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "0.0.1.0";
    private readonly List<string> commandsAdded = [];

    internal static Plugin Instance { get; private set; } = null!;
    public Configuration Configuration { get; }
    public readonly WindowSystem WindowSystem = new("Starflow");
    internal Engine Engine { get; }

    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly AskWindow askWindow;
    private readonly HelpWindow helpWindow;
    private readonly PluginsWindow pluginsWindow;
    private readonly ActivityWindow activityWindow;
    private readonly MissedWindow missedWindow;
    private readonly ValuesWindow valuesWindow;
    private readonly VenueWindow venueWindow;
    private bool paused;
    private TimeSpan? pauseUntil;
    private int askSeen;

    public Plugin()
    {
        Instance = this;
        Configuration = Configuration.Load();
        Sounds.Own = Configuration.SoundNames;
        if (Configuration.PollSec <= 0) Configuration.PollSec = 0.4f;
        Backups.Daily(Configuration);
        Engine = new Engine(Configuration);
        Eval.PluginLoaded = Bridges.PluginLoaded;
        Eval.PluginFind = Bridges.FindPlugin;
        Eval.PluginAnswer = Bridges.CardAnswer;
        Eval.LiveText = Bridges.LiveText;
        Eval.AskedText = Bridges.AskedText;
        Eval.PluginEvent = Bridges.Events.Last;
        Eval.AnswerChanged = Bridges.AnswerChanged;
        Eval.InfoBarText = Bridges.InfoBarText;
        Eval.PluginWindows = PluginWindows.Open;
        EventNames.Mine = name => Configuration.EventNames.GetValueOrDefault(name);
        Eval.EmotesWatched = () => EmoteWatch.Available;
        Eval.ZoneName = GameData.ZoneName;
        Eval.DutyName = GameData.DutyName;
        Eval.ItemName = GameData.ItemName;
        Eval.GlassesName = GameData.GlassesName;
        Eval.DyeName = GameData.DyeName;
        FlowSwitch.FlowById = id => Configuration.Flows.Find(f => f.Id == id);
        SavedLists.NameById = id => Configuration.Lists.Find(l => l.Id == id)?.Name ?? string.Empty;

        WarmUp.Start();
        GameData.Warm();
        mainWindow = new MainWindow(this);
        configWindow = new ConfigWindow(this);
        askWindow = new AskWindow(this);
        helpWindow = new HelpWindow(this);
        pluginsWindow = new PluginsWindow(this, mainWindow);
        activityWindow = new ActivityWindow(this);
        missedWindow = new MissedWindow(this);
        valuesWindow = new ValuesWindow(this);
        venueWindow = new VenueWindow(this);
        Engine.Watched = () => mainWindow.IsOpen || venueWindow.IsOpen || helpWindow.IsOpen || valuesWindow.IsOpen || activityWindow.IsOpen
            || (Configuration.ShowQuick && Configuration.Quick.Exists(q => q.Act == QuickButtons.Line));
        Engine.Waking = GameWatch.Moments.Rest;
        WindowSystem.AddWindow(mainWindow);
        WindowSystem.AddWindow(configWindow);
        WindowSystem.AddWindow(askWindow);
        WindowSystem.AddWindow(new TimerWindow(this));
        WindowSystem.AddWindow(helpWindow);
        WindowSystem.AddWindow(pluginsWindow);
        WindowSystem.AddWindow(activityWindow);
        WindowSystem.AddWindow(missedWindow);
        WindowSystem.AddWindow(valuesWindow);
        WindowSystem.AddWindow(venueWindow);
        WindowSystem.AddWindow(new SongWindow(this));
        WindowSystem.AddWindow(new QuickWindow(this));

        foreach (var name in OwnCommands.Names)
        {
            // Another plugin may already have the name. Only the ones Starflow got are taken away on unload.
            if (CommandManager.AddHandler(name, new CommandInfo(OnCommand) { HelpMessage = $"Open Starflow. {name} help lists the rest." })) commandsAdded.Add(name);
            else Log.Warning("{Name} is taken by another plugin", name);
        }

        PluginInterface.UiBuilder.Draw += DrawWindows;
        ShowInScenes();
        PluginInterface.UiBuilder.Draw += Banner.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfig;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMain;
        Framework.Update += OnFramework;
        ClientState.TerritoryChanged += OnTerritory;
        ClientState.Logout += OnLogout;
        PluginInterface.ActivePluginsChanged += OnPlugins;
        ChatWatch.Start();
        EmoteWatch.Start();
        GameWatch.Start();
        OwnNameplate.Start();
        BardMute.CheckLast(Configuration);
        PlayerMenu.Start();

        if (Configuration.OpenUiOnLoad) mainWindow.IsOpen = true;
    }

    public void Dispose()
    {
        // Unloading (disable, update, reload) puts back the game settings and Penumbra changes that running
        // flows made, the same as logging out. A half-sent queue is dropped, not finished.
        try
        {
            Framework.RunOnFrameworkThread(() =>
            {
                Engine.Reset(!Framework.IsFrameworkUnloading && ClientState.IsLoggedIn && ObjectTable.LocalPlayer is not null);
                Actions.Fader.Finish();
                BardMute.Stop();
                OwnNameplate.Set(null);
                Plates.Clear();
            }).Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex) { Log.Warning(ex, "Could not put settings back on unload"); }
        Framework.Update -= OnFramework;
        ClientState.TerritoryChanged -= OnTerritory;
        ClientState.Logout -= OnLogout;
        PluginInterface.ActivePluginsChanged -= OnPlugins;
        Configuration.Saver.Flush(SaveKeeper.Now);
        if (Configuration.Saver.State == SaveState.Failed) Log.Error("The last changes could not be saved: {Error}", Configuration.Saver.Error);
        PlayerMenu.Stop();
        ChatWatch.Stop();
        EmoteWatch.Stop();
        GameWatch.Stop();
        Speech.Stop();
        SoundFiles.Close();
        OwnNameplate.Stop();
        Bridges.StopMoodles();
        Bridges.StopWatching();
        ScreenWatch.Listen(false);
        ItemWatch.Listen(false);
        AbilityWatch.Stop();
        Links.Clear();
        Bridges.HearLooks(false);
        Bridges.Events.Dispose();
        InfoBar.Close();
        PluginInterface.UiBuilder.Draw -= DrawWindows;
        PluginInterface.UiBuilder.Draw -= Banner.Draw;
        Banner.Stop();
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfig;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMain;
        WindowSystem.RemoveAllWindows();
        foreach (var name in commandsAdded) CommandManager.RemoveHandler(name);
    }

    // Dalamud hides a whole plugin in GPose and cutscenes, or none of it. For the banner alone, the windows step aside here.
    public void ShowInScenes() => PluginInterface.UiBuilder.DisableGposeUiHide = PluginInterface.UiBuilder.DisableCutsceneUiHide = Configuration.BannerAnyway;

    private void DrawWindows()
    {
        if (Configuration.BannerAnyway && (ClientState.IsGPosing || Condition[ConditionFlag.OccupiedInCutSceneEvent] || Condition[ConditionFlag.WatchingCutscene] || Condition[ConditionFlag.WatchingCutscene78])) return;
        if (!WarmUp.Ready) return;
        var began = Stalls.Begin();
        PluginWindows.Read();
        Stalls.End(began, "Looking at Plugin Windows");
        began = Stalls.Begin();
        WindowSystem.Draw();
        Stalls.End(began, "Drawing Windows");
    }

    public IReadOnlyList<string> CommandNames => commandsAdded;
    public bool IsPaused => paused;
    public void TogglePause()
    {
        paused = !paused;
        pauseUntil = null;
        Notify(paused ? "Paused." : "Resumed.");
        if (!paused) Engine.Tick(true);
    }
    public void ToggleConfig() => configWindow.Toggle();
    public void ToggleMain() => mainWindow.Toggle();
    public void ToggleHelp() => helpWindow.Toggle();
    public void TogglePlugins() => pluginsWindow.Toggle();
    public void OpenJournal(string page) => activityWindow.ShowJournal(page);
    public void OpenWatch() => pluginsWindow.ShowWatch();
    public void OpenHelp(string tab) => helpWindow.Show(tab);
    public void OpenActivity(FlowItem? flow) => activityWindow.Show(flow);
    public void OpenCheck() => activityWindow.ShowCheck();
    public void OpenValues() => valuesWindow.IsOpen = true;
    public void OpenVenue(string tab) => venueWindow.Open(tab);
    public void CameBack() => missedWindow.Back();
    public void OpenAsk() => askWindow.IsOpen = true;
    public void OpenFlow(string id) { mainWindow.OpenFlow(id); }

    public static void Notify(string text)
    {
        if (Instance is { Configuration.NotifyInChat: false }) return;
        try { Chat.Print("[Starflow] " + text); }
        catch { /* chat not ready */ }
    }

    public FlowItem? Find(string name) =>
        Configuration.Flows.FirstOrDefault(f => f.Token.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    private bool saveFailed;

    private void KeepSaved()
    {
        var saver = Configuration.Saver;
        saver.Tick(SaveKeeper.Now);
        var failed = saver.State == SaveState.Failed;
        if (failed == saveFailed) return;
        saveFailed = failed;
        if (failed) Log.Error("Could not save the settings: {Error}", saver.Error);
        Notify(failed ? $"Your last changes aren't saved yet: {saver.Error} Starflow keeps trying." : "Your changes are saved now.");
    }

    // Zones you've been in since Starflow loaded, newest first.
    internal List<uint> Visited { get; } = [];

    private void OnFramework(IFramework _)
    {
        KeepSaved();
        BardMute.Tick();
        Engine.Advance(Framework.UpdateDelta);
        Actions.Fader.Tick(Engine.Clock);
        InfoBar.Tick(this);
        if (paused && pauseUntil is TimeSpan until && Engine.Clock >= until)
        {
            paused = false;
            pauseUntil = null;
            Notify("Pause ended.");
        }

        // The game says you're leaving a moment before it says you're out. Flows don't start again in between.
        if (leaving is { } since)
        {
            if (ClientState.IsLoggedIn && Engine.Clock - since < TimeSpan.FromSeconds(10)) return;
            leaving = null;
        }

        if (!ClientState.IsLoggedIn) GameWatch.LoggedOut();
        else if (ObjectTable.LocalPlayer is null)
        {
            Engine.Hold();
            return;
        }
        else
        {
            RememberCharacter();
            Backups.Daily(Configuration);
        }
        if (paused || !WarmUp.Ready) return;
        var began = Stalls.Begin();
        KeepUp();
        Stalls.End(began, "Working Out What to Follow");
        Engine.Tick(false);
        if (GameWatch.Moments.MissedTells > 0 && Engine.Clock >= nextAway)
        {
            nextAway = Engine.Clock + TimeSpan.FromSeconds(0.5);
            GameWatch.LookAway();
        }
        OwnedThing.Tick();
        if (Configuration.Timers.Count > 0 && Configuration.Timers.Find(t => t.Tell && t.Ends <= DateTime.UtcNow) is { } done)
        {
            done.Tell = false;
            Configuration.Save();
            Notify($"{done.Name} is done.");
        }
        // Open only for a new ask. An ask that survives a zone line does not reopen the window.
        if (Engine.AskSerial != askSeen)
        {
            askSeen = Engine.AskSerial;
            if (Engine.Waiting > 0)
            {
                askWindow.IsOpen = true;
                Alerts.Prompt(Configuration, Engine.Waiting);
            }
        }
    }

    private (int Revision, bool Looking, bool Trying) upTo = (-1, false, false);
    private TimeSpan nextAway;
    private TimeSpan? nextEars;
    private Tracks following;

    // Works out what to listen to and what to follow, when a flow, a plugin, or an open window changes. Not on a timer.
    private void KeepUp()
    {
        var now = (Configuration.Revision, mainWindow.IsOpen || pluginsWindow.IsOpen, Engine.Trying);
        var moved = Bridges.PluginsChanged();
        Bridges.WatchTick(moved);
        // An update may have mended it.
        if (moved) foreach (var link in Bridges.SyncLinks) link.Mend();
        if (moved || now != upTo || (nextEars is { } at && Engine.Clock >= at))
        {
            upTo = now;
            nextEars = null;
            var all = now.Item2 || now.Trying;
            var used = Configuration.Flows.Where(f => all || Engine.IsOn(f) || Engine.IsActive(f.Id)).ToList();
            following = all ? Tracks.All : Following.For(used);
            World.Follows = following;
            ScreenWatch.Listen(ScreenWatch.Wanted);
            ItemWatch.Listen((following & Tracks.Items) != 0);
            AbilityWatch.Listen((following & Tracks.Abilities) != 0);
            Bridges.HearLooks((following & Tracks.Looks) != 0);
            // An event nobody has said the shape of yet can't be heard. It is looked for again while a flow waits for it.
            if (!Bridges.SyncEvents(used)) nextEars = Engine.Clock + TimeSpan.FromSeconds(30);
        }
        World.Follows = following;
    }

    // Dalamud tells every plugin when one turns on or off, from any thread.
    private static void OnPlugins(Dalamud.Plugin.IActivePluginsChangedEventArgs _) => Bridges.PluginsMoved();

    // Runs once per character, and after that only when a setting changed. Keeps the list of characters seen for the Character card's picker, and,
    // with "Remember On and Off per Character", switches flows to how they were left on this character.
    private void RememberCharacter()
    {
        if (remembered == Configuration.Revision) return;
        var player = ObjectTable.LocalPlayer;
        var name = player?.Name.TextValue ?? string.Empty;
        if (name.Length == 0) return;
        var home = player?.HomeWorld.ValueNullable?.Name.ToString() ?? string.Empty;
        var key = home.Length == 0 ? name : name + "@" + home;
        var cfg = Configuration;

        if (key != lastCharacter)
        {
            lastCharacter = key;
            if (!cfg.Characters.Exists(c => c.Equals(key, StringComparison.OrdinalIgnoreCase)))
            {
                cfg.Characters.Add(key);
                cfg.Characters.Sort(StringComparer.OrdinalIgnoreCase);
                cfg.Save();
            }
            if (cfg.PerCharacterOnOff && cfg.CharacterOnOff.TryGetValue(key, out var saved))
            {
                var switched = FlowSwitch.Put(saved, cfg.Flows, cfg.Folders, cfg.FoldersOff);
                if (switched > 0)
                {
                    cfg.Save();
                    Notify($"Switched {switched} flow{(switched == 1 ? string.Empty : "s")} or folder{(switched == 1 ? string.Empty : "s")} to how you left {(switched == 1 ? "it" : "them")} on {name}.");
                }
            }
        }

        remembered = cfg.Revision;
        if (!cfg.PerCharacterOnOff) return;
        // Record this character's on/off as it changes. The first time a character is seen, its flows keep their current state.
        if (!cfg.CharacterOnOff.TryGetValue(key, out var map))
        {
            map = new Dictionary<string, bool>(StringComparer.Ordinal);
            cfg.CharacterOnOff[key] = map;
        }
        var changed = false;
        foreach (var (id, on) in FlowSwitch.Switches(cfg.Flows, cfg.Folders, cfg.FoldersOff))
        {
            if (map.TryGetValue(id, out var was) && was == on) continue;
            map[id] = on;
            changed = true;
        }
        if (changed) cfg.Save();
    }

    private string lastCharacter = string.Empty;
    // The settings this character was last remembered with, or null when that has to be done again.
    private int? remembered;

    private void OnTerritory(uint zone)
    {
        Visited.Remove(zone);
        Visited.Insert(0, zone);
        if (Visited.Count > 20) Visited.RemoveAt(20);
        // The zone check is only hurried along when there is something to check.
        if (!paused && leaving is null && !Engine.Resting) Engine.Tick(true);
        nextEars = Engine.Clock;
    }

    private TimeSpan? leaving;

    private void OnLogout(int type, int code)
    {
        Engine.Reset();
        OwnedThing.Drop();
        OwnNameplate.Set(null);
        Plates.Clear();
        Bridges.RestMoodles();
        Configuration.Saver.Flush(SaveKeeper.Now);
        leaving = Engine.Clock;
        remembered = null;
    }

    // /fl on, off, and toggle, for macros and hotbars.
    private void SwitchByName(string how, string name)
    {
        var cfg = Configuration;
        if (FlowSwitch.Named(cfg.Flows, cfg.Folders, name) is not { } target)
        {
            Notify(name.Length == 0 ? $"Name a flow or folder: /fl {how} Name" : $"No flow or folder named {name}");
            return;
        }
        var folder = FlowSwitch.FolderOf(target);
        var flow = folder is null ? FlowSwitch.FlowById(target) : null;
        var on = how == "toggle" ? !(folder is not null ? FlowSwitch.FolderOn(cfg.FoldersOff, folder) : flow!.Enabled) : how == "on";
        if (on && flow is not null && Catalog.Missing(flow) is { Count: > 0 } gaps)
        {
            Notify($"{flow.Name} is not ready to run: {gaps[0]}.");
            return;
        }
        if (folder is not null) FlowSwitch.SetFolder(cfg.FoldersOff, folder, on);
        else flow!.Enabled = on;
        cfg.Save();
        Notify($"{FlowSwitch.Name(target)} is {(on ? "on" : "off")}.");
    }

    private void OnCommand(string command, string args)
    {
        var text = (args ?? string.Empty).Trim();
        var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var key = parts.Length == 0 ? string.Empty : parts[0].ToLowerInvariant();
        switch (key)
        {
            case "help":
                Notify("/starflow, /flow, or /fl — window. All three work the same.");
                Notify("/fl Name — run Do once, without turning the flow on");
                Notify("/fl stop Name — After, then revert");
                Notify("/fl on | off | toggle Name — switch a flow or a folder");
                Notify("/fl try Name — run it for a minute, then put things back");
                Notify("/fl why Name — conditions");
                Notify("/fl dry Name — Do list");
                Notify("/fl buttons — show or hide Quick Buttons");
                Notify("/fl timer 10 Tea — a 10 minute timer, and /fl timer off Tea to stop it");
                Notify("/fl venue — hours, door count, regulars, and set list. /fl song next for the next song");
                Notify("/fl now | zone | plugins | values | log | check | pause | resume | prompts | config");
                helpWindow.IsOpen = true;
                break;
            case "config": ToggleConfig(); break;
            case "plugins": TogglePlugins(); break;
            case "buttons" or "quick":
                Configuration.ShowQuick = !Configuration.ShowQuick;
                Configuration.Save();
                Notify(Configuration.ShowQuick ? "Quick Buttons are on screen." : "Quick Buttons are hidden.");
                break;
            case "values": OpenValues(); break;
            case "venue": OpenVenue(string.Empty); break;
            case "song" or "songs":
            {
                var songs = Configuration.Venue.Songs;
                var step = parts.Length > 1 ? parts[1].Trim().ToLowerInvariant() : string.Empty;
                if (songs.Songs.Count == 0 || step.Length == 0) OpenVenue("Set List");
                else if (Array.IndexOf(SetList.Keys, step) < 0) Notify("Say what to do: /fl song next, back, start, or stop");
                else
                {
                    if (songs.Step(step, DateTime.UtcNow)) Configuration.Save();
                    Notify(songs.On ? "Song " + songs.Say(DateTime.Now) : "The set is over.");
                }
                break;
            }
            case "log" or "activity": OpenActivity(null); break;
            case "check": OpenCheck(); break;
            case "zone" or "where":
            {
                Engine.Tick(true);
                var w = Engine.Last;
                Notify(w.Line());
                if (w.CharacterKey.Length > 0) Notify("Character: " + w.CharacterKey);
                if (w.Housing.InWard) Notify("Housing: " + w.Housing.Line());
                break;
            }
            case "ask" or "prompts" or "prompt": OpenAsk(); break;
            case "now":
                Engine.Tick(true);
                var names = Engine.ActiveNames().ToList();
                Notify(names.Count == 0 ? "No flow is on." : "On: " + string.Join(", ", names));
                break;
            case "pause":
                paused = true;
                if (parts.Length > 1 && int.TryParse(parts[1], out var secs) && secs > 0)
                {
                    pauseUntil = Engine.Clock + TimeSpan.FromSeconds(secs);
                    Notify($"Paused {secs}s.");
                }
                else
                {
                    pauseUntil = null;
                    Notify("Paused.");
                }
                break;
            case "resume":
                paused = false;
                pauseUntil = null;
                Notify("Resumed.");
                Engine.Tick(true);
                break;
            case "stop":
            {
                var name = parts.Length > 1 ? parts[1] : string.Empty;
                var flow = string.IsNullOrWhiteSpace(name) ? null : Find(name);
                if (flow is null) Notify("Name a flow: /fl stop Name");
                else Engine.Stop(flow, false);
                break;
            }
            case "on" or "off" or "toggle":
                SwitchByName(key, parts.Length > 1 ? parts[1] : string.Empty);
                break;
            case "timer":
            {
                var words = parts.Length > 1 ? parts[1].Trim() : string.Empty;
                if (words.StartsWith("off", StringComparison.OrdinalIgnoreCase))
                {
                    var which = Timers.Name(words[3..]);
                    Notify(Timers.End(Configuration.Timers, which) ? $"{which} stopped." : $"No timer called {which}.");
                    Configuration.Save();
                }
                else if (!Timers.TryRead(words, out var length, out var called)) Notify("Say how long: /fl timer 10 Tea, or 90s, or 1h");
                else if (!Timers.Start(Configuration.Timers, called, length, DateTime.UtcNow, true, true)) Notify("Too many timers are running.");
                else
                {
                    Configuration.Save();
                    Notify($"{called}: {Timing.SayMs(length)}.");
                }
                break;
            }
            case "try":
            {
                var name = parts.Length > 1 ? parts[1] : string.Empty;
                var flow = string.IsNullOrWhiteSpace(name) ? null : Find(name);
                if (flow is null) Notify("Name a flow: /fl try Name");
                else if (Catalog.Missing(flow) is { Count: > 0 } gaps) Notify($"{flow.Name} is not ready to run: {gaps[0]}.");
                else
                {
                    Engine.Try(flow);
                    Notify($"Trying {flow.Name} for a minute.");
                }
                break;
            }
            case "why":
            {
                var name = parts.Length > 1 ? parts[1] : string.Empty;
                var flow = string.IsNullOrWhiteSpace(name) ? null : Find(name);
                if (flow is null) Notify("Name a flow: /fl why Name");
                else foreach (var line in Engine.Why(flow)) Notify(line);
                break;
            }
            case "dry":
            {
                var name = parts.Length > 1 ? parts[1] : string.Empty;
                var flow = string.IsNullOrWhiteSpace(name) ? null : Find(name);
                if (flow is null) Notify("Name a flow: /fl dry Name");
                else foreach (var line in Engine.Dry(flow)) Notify(line);
                break;
            }
            case "":
                ToggleMain();
                break;
            default:
            {
                var flow = Find(text);
                if (flow is null)
                {
                    Notify($"No flow named {text}");
                    ToggleMain();
                    break;
                }
                Engine.RunOnce(flow);
                Notify($"Ran {flow.Name} once. Cards that would need to be put back are skipped unless the flow is on.");
                break;
            }
        }
    }
}
