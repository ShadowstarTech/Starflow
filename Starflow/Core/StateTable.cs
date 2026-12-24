using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Busy: the game can also call you Occupied during it.
public sealed record StateInfo(string Key, string Label, string Group, string Hint, string Find = "", bool Busy = false);

// Everything the State card can match: what you're doing, and which mode the game is in. To add one, add a row here
// and read it in Game/WorldCapture.cs. No Dalamud types, so it can be tested.
public static class StateTable
{
    public static readonly string[] Groups = ["Modes", "Doing", "Moving", "Fights and Duties", "Games", "Where", "You and Others", "Logging In"];

    public static readonly IReadOnlyList<StateInfo> All =
    [
        new("GPose", "GPose", "Modes", "You're in Group Pose.", "group pose photo screenshot camera", true),
        new("BuildMode", "Build Mode", "Modes", "You're placing, moving, or storing furniture.", "housing furnishing decorating layout", true),
        new("Performing", "Playing Bard Music", "Modes", "Your instrument is out.", "performing performance instrument ensemble"),
        new("Cutscene", "Cutscene", "Modes", "A cutscene is playing. GPose doesn't count.", "movie story"),
        new("IdleCamera", "Idle Camera", "Modes", "The camera is wandering on its own.", "afk icam away"),
        new("FirstPerson", "First Person", "Modes", "The camera is zoomed all the way in.", "view camera"),
        new("HudHidden", "HUD Hidden", "Modes", "You hid the game's HUD.", "ui interface scroll lock"),
        new("Typing", "Typing", "Modes", "The cursor is in a chat or text box of the game.", "chat text writing"),
        new("EditingPortrait", "Editing a Portrait", "Modes", "You're editing a portrait or plate.", "adventurer plate", true),
        new("StrategyBoard", "Editing a Strategy Board", "Modes", "You have a strategy board open to edit.", "raid plan", true),
        new("DutyRecorder", "Duty Recorder", "Modes", "You're watching a recorded duty.", "replay playback", true),
        new("PartyFinder", "Party Finder Listing Up", "You and Others", "You're recruiting: your own listing is up in the Party Finder.", "pf recruiting recruitment active"),
        new("RolePlaying", "Role Playing", "Modes", "The game's own role-play scenes, not the online status.", "rp quest", true),

        new("Crafting", "Crafting", "Doing", "You're crafting or about to.", "synthesis"),
        new("Melding", "Melding Materia", "Doing", "You're melding materia.", "meld", true),
        new("Gathering", "Gathering", "Doing", "You're at a gathering point.", "mining botany"),
        new("Fishing", "Fishing", "Doing", "Your line is out.", "fisher"),
        new("Carrying", "Carrying Something", "Doing", "You're carrying an object or item.", "hold"),
        new("Casting", "Casting", "Doing", "You're casting.", "spell teleport"),
        new("Emoting", "Emoting", "Doing", "You're in an emote.", "dance"),
        new("Sitting", "Sitting", "Doing", "You're sitting or lying down.", "doze sleep groundsit"),
        new("Trade", "Trade", "Doing", "A trade window is open.", "trading", true),
        new("Talking", "Talking", "Doing", "You're talking to an NPC or in an event.", "npc quest dialog", true),
        new("SummoningBell", "At a Summoning Bell", "Doing", "You're using a summoning bell.", "retainer", true),
        new("Occupied", "Occupied", "Doing", "The game says you're busy with something.", "busy"),

        new("Mounted", "Mounted", "Moving", "You're on a mount, yours or someone else's.", "riding"),
        new("Passenger", "Passenger", "Moving", "You're riding on someone else's mount.", "pillion riding"),
        new("Flying", "Flying", "Moving", "You're flying.", "air"),
        new("Swimming", "Swimming", "Moving", "You're on the water.", "water"),
        new("Diving", "Diving", "Moving", "You're under the water.", "underwater"),
        new("Jumping", "Jumping", "Moving", "You're in the air from a jump.", "fall"),
        new("Walking", "Walking", "Moving", "Walk mode is on, instead of running.", "rp slow"),
        new("AutoRun", "Auto-Run", "Moving", "You're running on your own.", "autorun automatic"),
        new("BetweenAreas", "Between Areas", "Moving", "A loading screen.", "zone teleport loading"),
        new("WorldVisit", "Waiting to Visit a World", "Moving", "You're in line to visit another world.", "server travel queue"),

        new("InCombat", "In Combat", "Fights and Duties", "You're in combat.", "fight battle"),
        new("WeaponDrawn", "Weapon Drawn", "Fights and Duties", "Your weapon is out.", "sheathe battle stance"),
        new("Dead", "Dead", "Fights and Duties", "You're knocked out.", "ko raise unconscious"),
        new("Stealthed", "Stealthed", "Fights and Duties", "You're hidden or sneaking.", "hide sneak"),
        new("Transformed", "Transformed", "Fights and Duties", "You're turned into something else.", "morph"),
        new("InQueue", "In Queue", "Fights and Duties", "You're waiting in a duty queue.", "duty finder"),
        new("DutyReady", "Duty Ready", "Fights and Duties", "Your queue popped.", "pop commence"),
        new("InDuty", "In Duty", "Fights and Duties", "You're in a duty.", "dungeon raid trial instance"),
        new("DeepDungeon", "Deep Dungeon", "Fights and Duties", "You're in a deep dungeon.", "palace heaven eureka orthos"),
        new("PvP", "PvP", "Fights and Duties", "You're in a PvP area or match.", "frontline crystalline conflict"),
        new("DuelingArea", "Dueling Area", "Fights and Duties", "You're where duels are allowed.", "wolves den"),

        new("ChocoboRacing", "Chocobo Racing", "Games", "You're in a chocobo race.", "gold saucer"),
        new("Verminion", "Lord of Verminion", "Games", "You're playing Lord of Verminion.", "gold saucer minions"),
        new("MiniGame", "Mini-Game", "Games", "You're playing a Gold Saucer mini-game.", "cuff limb"),

        new("Town", "Town", "Where", "You're in a city.", "city"),
        new("Overworld", "Overworld", "Where", "You're out in the open world.", "field zone"),
        new("Inn", "Inn", "Where", "You're in an inn room.", "room"),
        new("Housing", "Housing", "Where", "You're in a housing ward, house, or workshop.", "home house ward"),
        new("GoldSaucer", "Gold Saucer", "Where", "You're at the Gold Saucer.", "mgp"),

        new("Accessory", "Fashion Accessory Out", "You and Others", "You have a fashion accessory out.", "parasol wings umbrella"),
        new("Disguised", "Disguised", "You and Others", "You're wearing a guise.", "costume"),
        new("Background", "Game in the Background", "You and Others", "Another window is in front of the game.", "alt tab window"),
        new("HasTarget", "Has Target", "You and Others", "You have something targeted."),
        new("Targeted", "Targeted", "You and Others", "A player nearby is targeting you."),
        new("InParty", "In Party", "You and Others", "You're in a party.", "group"),
        new("PartyLeader", "Party Leader", "You and Others", "You lead the party.", "lead"),
        new("PluginBusy", "Plugin Busy", "You and Others", "Another plugin says it's working.", "autoretainer artisan"),

        new("LoggedIn", "Logged In", "Logging In", "A character is logged in.", "character in game"),
        new("LoggedOut", "Logged Out", "Logging In", "No character is in: the title screen, character select, or character creation.", "not logged in lobby login"),
        new("TitleScreen", "Title Screen", "Logging In", "You're at the title screen.", "start menu main logged out"),
        new("CharacterSelect", "Character Select", "Logging In", "You're at the list of your characters.", "selection screen lobby logged out"),
        new("CharacterCreation", "Character Creation", "Logging In", "You're making a character.", "maker new logged out"),
    ];

    public static StateInfo? Find(string? key) => All.FirstOrDefault(s => s.Key.Equals((key ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Label(string? key) => Find(key)?.Label ?? CardTable.Spaced(key);

    // In the list's order: by group, then by name. Labels that start with the search come first.
    public static IReadOnlyList<StateInfo> Search(string? text)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return
        [
            .. All.Where(s => Array.TrueForAll(words, w => $"{s.Label} {s.Key} {s.Find}".Contains(w, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(s => words.Length == 0 || s.Label.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(s => Array.IndexOf(Groups, s.Group))
                .ThenBy(s => s.Label, StringComparer.OrdinalIgnoreCase),
        ];
    }
}
