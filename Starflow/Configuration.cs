using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace Starflow;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public bool NotifyInChat { get; set; } = true;
    public bool OpenUiOnLoad { get; set; }
    public bool QuietInCutscene { get; set; } = true;
    public bool QuietInGpose { get; set; } = true;
    public bool QuietInCombat { get; set; }
    public bool QuietInDuty { get; set; }
    public bool QuietBetweenAreas { get; set; } = true;
    public bool QuietWhenOccupied { get; set; } = true;
    public bool QuietWhenDead { get; set; } = true;
    public bool QuietWhenTargeting { get; set; }
    public bool QuietWhenTargeted { get; set; }
    public bool QuietWhenEmoting { get; set; }
    // Hold flows while another plugin reports a run in progress (AutoRetainer, Artisan, vnavmesh, ...).
    public bool QuietWhenPluginBusy { get; set; }
    // When a flow waits for a yes: a toast, and a chat sound effect (1-16, 0 for none).
    public bool PromptToast { get; set; } = true;
    public int PromptSound { get; set; }
    // A box with the tells that came while you were Away or in another window, once you are back.
    public bool MissedBox { get; set; }
    // Saved search comments to pick from on the Search comment card.
    public List<string> CommentTemplates { get; set; } = [];
    // Characters seen logged in, as First Last@HomeWorld, for the Character card's picker.
    public List<string> Characters { get; set; } = [];
    // Remember which flows are on for each character, and switch them when you change characters.
    public bool PerCharacterOnOff { get; set; }
    // Character key (First Last@HomeWorld) to flow id to on.
    public Dictionary<string, Dictionary<string, bool>> CharacterOnOff { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public float PollSec { get; set; } = 0.4f;
    // 0 sorts the list by priority, then name. 1 sorts by name.
    public int ListSort { get; set; }
    // True wraps and squeezes column contents to fit. False keeps rows on one line with a sideways scroll bar.
    public bool WrapColumns { get; set; } = true;
    public List<FlowItem> Flows { get; set; } = [];
    public List<string> Folders { get; set; } = [];
    // Folders that are switched off. Their flows rest, and keep their own On ticks for when the folder comes back.
    public List<string> FoldersOff { get; set; } = [];
    // Folders where switching one flow on switches the others off.
    public List<string> FoldersOne { get; set; } = [];
    // Opening hours, the set list, and your regulars.
    public VenueBook Venue { get; set; } = new();
    // On screen: which flows are on in the server info bar, and a bar of buttons.
    public bool InfoBar { get; set; }
    public bool ShowQuick { get; set; }
    // Starflow on the menu when you right-click a player.
    public bool PlayerMenu { get; set; } = true;
    public bool QuickLocked { get; set; }
    public bool QuickStacked { get; set; }
    public List<QuickButton> Quick { get; set; } = [];
    // Look on GitHub, once after the game starts, whether a shared flow you added has a newer version.
    public bool LookForNewer { get; set; } = true;
    // Timers that are running, and ones that just ran out.
    public List<RunningTimer> Timers { get; set; } = [];
    // When each character's retainers come back, as First Last@HomeWorld to Unix times. Read at a summoning bell.
    public Dictionary<string, List<uint>> Ventures { get; set; } = [];
    // Named lists that several cards can use.
    public List<SavedList> Lists { get; set; } = [];
    // Flows you deleted, newest first.
    public List<DeletedFlow> Deleted { get; set; } = [];
    // What Set Value cards and the Moodles savestate remembered. Kept here and not on flows, so sharing a flow leaves them out.
    public List<SavedValue> Saved { get; set; } = [];
    // Simple: + Add shows the most used cards, and a flow its main options. Starts on for someone new, and stays off for anyone who had Starflow before.
    public bool Simple { get; set; }
    // Card types added most recently, newest first. The + Add list shows these on top.
    public List<string> RecentCards { get; set; } = [];
    // What flows changed and have not put back yet.
    public List<Leftover> Leftovers { get; set; } = [];
    // The banner also shows in GPose and cutscenes, where Dalamud hides plugins.
    public bool BannerAnyway { get; set; }

    // Mute a Bard reads the game's sound list, so it waits for a yes. Running is only true while it does.
    // Pair requests: reads and answers them inside the sync plugins.
    public bool SyncLinks { get; set; }
    public bool MuteBards { get; set; }
    public bool MuteBardsRunning { get; set; }
    // Your own names for the game's menu sounds.
    public Dictionary<int, string> SoundNames { get; set; } = [];

    // Shared functions the player said are safe to ask again and again. Kept here and not on the card, so an
    // imported flow cannot bring its own yes.
    public List<string> TrustedReads { get; set; } = [];
    // Your own names for plugin events.
    public Dictionary<string, string> EventNames { get; set; } = [];

    // Goes up with every save, so the main window knows when to look for a change to undo.
    internal int Revision { get; private set; }

    // A mark that changes with every write, so the file can be checked afterwards.
    public long SaveStamp { get; set; }

    internal SaveKeeper Saver { get; }

    public Configuration() => Saver = new SaveKeeper(WriteFile, CheckFile);

    // The change counts right away. The file is written a moment later, by Saver.
    public void Save()
    {
        Revision++;
        Saver.Changed(SaveKeeper.Now);
    }

    private void WriteFile(long mark)
    {
        SaveStamp = mark;
        Plugin.PluginInterface.SavePluginConfig(this);
    }

    private static string? CheckFile(long mark)
    {
        var file = Plugin.PluginInterface.ConfigFile.FullName;
        if (!System.IO.File.Exists(file)) return "The settings file isn't there.";
        var text = System.IO.File.ReadAllText(file);
        return System.Text.RegularExpressions.Regex.IsMatch(text, $"\"{nameof(SaveStamp)}\"\\s*:\\s*{mark}\\b") && text.TrimEnd().EndsWith('}')
            ? null : "The settings file on disk is older than your changes.";
    }

    // Loads the saved settings. On the first run after the rename, brings over flows saved under the
    // plugin's earlier name, Flow. The old file is left where it is, as a backup.
    public static Configuration Load()
    {
        var cfg = Read();
        foreach (var flow in cfg.Flows) flow.Settle();
        if (SavedLists.Tidy(cfg.Lists, cfg.Flows)) cfg.Save();
        return cfg;
    }

    private static Configuration Read()
    {
        if (Plugin.PluginInterface.GetPluginConfig() is Configuration saved) return saved;
        try
        {
            var folder = Plugin.PluginInterface.ConfigFile.DirectoryName;
            var old = folder is null ? null : System.IO.Path.Combine(folder, "Flow.json");
            if (old is null || !System.IO.File.Exists(old)) return new Configuration { Simple = true };
            var text = System.IO.File.ReadAllText(old);
            // Type stamps name the old assembly. The shape is the same, so drop them and read it plainly.
            text = System.Text.RegularExpressions.Regex.Replace(text, "\"\\$type\"\\s*:\\s*\"[^\"]*\"\\s*,?", string.Empty);
            var moved = Newtonsoft.Json.JsonConvert.DeserializeObject<Configuration>(text);
            if (moved is null) return new Configuration();
            moved.Save();
            Plugin.Log.Information("Brought {Count} flows over from Flow.json", moved.Flows.Count);
            return moved;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Could not bring settings over from Flow.json");
            return new Configuration();
        }
    }
}
