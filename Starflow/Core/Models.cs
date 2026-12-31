using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Starflow;

public enum Section
{
    When = 0,
    Do = 1,
    Until = 2,
    After = 3,
}

public enum Join
{
    All = 0,
    Any = 1,
}

public enum RunMode
{
    // Older flows only. Settle turns it into an unticked flow on Prompt.
    Off = 0,
    Ask = 1,
    Auto = 2,
}

public enum StopMode
{
    Revert = 0,
    Keep = 1,
}

public static class CardType
{
    public const string State = "state";
    public const string Job = "job";
    public const string Role = "role";
    public const string Zone = "zone";
    public const string Region = "region";
    public const string World = "world";
    public const string DataCenter = "dc";
    public const string Account = "account";
    public const string Place = "place";
    public const string Housing = "housing";
    public const string Duty = "duty";
    public const string Party = "party";
    public const string Group = "group";
    public const string Nearby = "nearby";
    public const string NearbyName = "nearby-name";
    public const string Level = "level";
    public const string Time = "time";
    public const string Weekday = "weekday";
    public const string Schedule = "schedule";
    public const string Weather = "weather";
    public const string Mount = "mount";
    public const string Status = "status";
    public const string Target = "target";
    public const string Plugin = "plugin";
    public const string Vitals = "vitals";
    public const string Effect = "effect";
    public const string Enmity = "enmity";
    public const string Hurt = "hurt";
    public const string PartyDown = "party-down";
    public const string HealthChange = "health-change";
    public const string GameWindow = "game-window";
    public const string Chat = "chat";
    public const string Character = "character";
    public const string Chance = "chance";
    public const string Tell = "tell";
    public const string MissedTells = "missed-tells";
    public const string Invited = "invited";
    public const string Friend = "friend";
    public const string PartyChange = "party-change";
    public const string Arrived = "arrived";
    public const string Commended = "commended";
    public const string DutyMoment = "duty-moment";

    public const string Command = "command";
    public const string Wait = "wait";
    public const string WaitUntil = "wait-until";
    public const string OnlyIf = "only-if";
    public const string Otherwise = "otherwise";
    public const string EitherWay = "either-way";
    public const string Again = "again";
    public const string Ask = "ask";
    public const string TimerSet = "timer-set";
    public const string Timer = "timer";
    public const string CopyText = "copy-text";
    public const string OpenLink = "open-link";
    public const string Journal = "journal";
    public const string Notice = "notice";
    public const string Setting = "setting";
    public const string Online = "online";
    public const string SearchComment = "search-comment";
    public const string PartyFinder = "party-finder";
    public const string GearSet = "gear-set";
    public const string HudLayout = "hud-layout";
    public const string BardMute = "bard-mute";
    public const string Collection = "collection";
    public const string PluginSet = "plugin-set";
    public const string Glamour = "glamour";
    public const string GlamourRevert = "glamour-revert";
    public const string GlamourItem = "glamour-item";
    public const string GlamourShow = "glamour-show";
    public const string PenumbraMod = "penumbra-mod";
    public const string PenumbraCollection = "penumbra-collection";
    public const string PenumbraReset = "penumbra-reset";
    public const string Logout = "logout";
    public const string CloseGame = "close-game";
    public const string Webhook = "webhook";
    public const string Lifestream = "lifestream";
    public const string Sound = "sound";
    public const string Emote = "emote";
    public const string Ability = "ability";
    public const string PluginControl = "plugin-control";
    public const string Speak = "speak";
    public const string Toast = "toast";
    public const string Banner = "banner";
    public const string Flash = "flash";
    public const string Answer = "answer";
    public const string SaveValue = "save-value";
    public const string Saved = "saved-value";
    public const string Moodle = "moodle";
    public const string MoodleKeep = "moodle-keep";
    public const string MoodleOn = "moodle-on";
    public const string PluginRead = "plugin-read";
    public const string PluginSetting = "plugin-setting";
    public const string PluginLive = "plugin-live";
    public const string PluginEvent = "plugin-event";
    public const string PluginWindow = "plugin-window";
    public const string InfoBar = "info-bar";
    public const string OnScreen = "on-screen";
    public const string LookChange = "look-change";
    public const string PairAsk = "pair-ask";
    public const string PairAnswer = "pair-answer";
    public const string Times = "times";
    public const string InOrder = "in-order";
    public const string Or = "or";
    public const string Every = "every";
    public const string Dailies = "dailies";
    public const string GotItem = "got-item";
    public const string LevelUp = "level-up";
    public const string PluginCall = "plugin-call";

    public const string NearPlayer = "near-player";
    public const string NearThing = "near-thing";
    public const string Spot = "spot";
    public const string Area = "area";
    public const string FishingHole = "fishing-hole";
    public const string MinionOut = "minion-out";
    public const string Minion = "minion";
    public const string MountUse = "mount-use";
    public const string AccessoryUse = "accessory-use";
    public const string Title = "title";
    public const string MoodleMade = "moodle-made";
    public const string MoodleMoment = "moodle-moment";
    public const string PlateLine = "plate-line";
    public const string PlateMark = "plate-mark";
    public const string PlatePart = "plate-part";
    public const string PlayerAction = "player-action";
    public const string Bags = "bags";
    public const string Gear = "gear";
    public const string GameTime = "game-time";
    public const string Opening = "opening";
    public const string DoorIs = "door-is";
    public const string GreetOnce = "greet-once";
    public const string SongChange = "song-change";
    public const string DoorCount = "door-count";
    public const string SongStep = "song-step";
    public const string Walk = "walk";
    public const string FlowState = "flow-state";
    public const string FlowSet = "flow-set";

    // The rest is read from the card table in the Cards folder.
    public static bool IsCondition(string type) => CardTable.Find(type)?.Condition == true;

    // Cards that read moment-to-moment play or other people. Their flows cannot send combat actions.
    public static bool IsReactive(string type) => CardTable.Find(type)?.Reactive == true;

    // Whether this card, as filled in, has something to put back.
    public static bool IsSlotted(Card card) => CardTable.Find(card.Type)?.Slotted?.Invoke(card) == true;
}

[Serializable]
public sealed class Card
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public Section Section { get; set; }
    public string Type { get; set; } = CardType.State;
    public string Value { get; set; } = string.Empty;
    public string Option { get; set; } = string.Empty;
    public string Extra { get; set; } = string.Empty;
    // What the pick in Option needs, when it needs a word of its own, such as an effect's name.
    public string Detail { get; set; } = string.Empty;
    public int Number { get; set; }
    public int WaitMs { get; set; }
    public int Repeat { get; set; } = 1;
    public bool Flag { get; set; } = true;
    public bool Not { get; set; }
    // With several values: all of them have to be true, not just one. Only for cards where that can happen.
    public bool All { get; set; }
    public bool Permanent { get; set; }
    public bool Inherit { get; set; }
    public bool Keep { get; set; }
    // For the few cards that can go either way: put it back when the flow stops. Off on cards made before there was a choice.
    public bool Back { get; set; }
    // Switched off: kept in the flow but skipped when it runs and when its conditions are checked.
    public bool Off { get; set; }
    // Do and After: cards with the same letter are a random pick. One of them runs each time. Blank always runs.
    public string Pick { get; set; } = string.Empty;
    // How often this one is picked next to the others in its group, 1 to 10.
    public int Weight { get; set; } = 1;
    // Do and After: other values next to this card's own. One of them all is used each time.
    public List<string> More { get; set; } = [];
    // The saved list this card's values come from, or blank. The values are on the card too.
    public string ListId { get; set; } = string.Empty;
    // The same for the names or effects a card keeps in Extra and Detail. Null, so share codes stay short.
    public string? ExtraListId { get; set; }
    public string? DetailListId { get; set; }
    // Plugin Status: the one piece of the answer to look at. Null is all of it.
    public string? Part { get; set; }
    // A short description you write. The card shows it in place of its label.
    public string Note { get; set; } = string.Empty;

    public const int NoteMax = 60;

    // The same card again, as a card of its own.
    public Card Copy()
    {
        var card = Same();
        card.Id = Guid.NewGuid().ToString("N");
        return card;
    }

    // A second object for the same card, id and all.
    internal Card Same()
    {
        var card = (Card)MemberwiseClone();
        card.More = [.. More ?? []];
        return card;
    }

    // What the card shows: your note if there is one, else the label.
    [JsonIgnore] public string Title => string.IsNullOrWhiteSpace(Note) ? Label : Note.Trim();

    // The label with your note after it, for /fl why and /fl dry.
    [JsonIgnore] public string Described => string.IsNullOrWhiteSpace(Note) ? Label : $"{Label} ({Note.Trim()})";

    [JsonIgnore] public string Label => Catalog.Label(this);
}

[Serializable]
public sealed class FlowItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New flow";
    public string Notes { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; }
    public RunMode Mode { get; set; } = RunMode.Auto;
    public StopMode OnStop { get; set; } = StopMode.Revert;
    public Join WhenJoin { get; set; } = Join.All;
    public Join UntilJoin { get; set; } = Join.Any;
    public float HoldSec { get; set; }
    // When has to stay false this long before the flow stops.
    public float LingerSec { get; set; }
    // Seconds from one start to the next, at the least.
    public float CooldownSec { get; set; }
    public bool IgnoreQuiet { get; set; }
    // For a flow added from Shared Flows: its file there, and the mark that file had. Null for your own flows.
    public string? SharedFrom { get; set; }
    public string? SharedMark { get; set; }
    public List<Card> Cards { get; set; } = [];

    // The On tick is the only on and off switch. Flows saved with the old Off mode come in unticked, on Prompt.
    public FlowItem Settle()
    {
        if (Mode != RunMode.Off) return this;
        Mode = RunMode.Ask;
        Enabled = false;
        return this;
    }

    [JsonIgnore] public string FolderKey => Folders.Clean(Folder);
    [JsonIgnore] public string Token => (Name ?? string.Empty).Trim();

    // The cards in a section that are switched on. Running and checking use these.
    public List<Card> Active(Section section) => In(section).FindAll(c => !c.Off);

    public List<Card> In(Section section)
    {
        var list = new List<Card>();
        foreach (var card in Cards)
        {
            if (card.Section == section) list.Add(card);
        }
        return list;
    }
}

public static class Folders
{
    public static string Clean(string? path)
    {
        var parts = (path ?? string.Empty).Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return string.Join('/', parts);
    }

    public static string Parent(string path)
    {
        var clean = Clean(path);
        var i = clean.LastIndexOf('/');
        return i < 0 ? string.Empty : clean[..i];
    }

    public static string Leaf(string path)
    {
        var clean = Clean(path);
        var i = clean.LastIndexOf('/');
        return i < 0 ? clean : clean[(i + 1)..];
    }

    public static bool Under(string path, string folder)
    {
        var p = Clean(path);
        var f = Clean(folder);
        if (f.Length == 0) return true;
        return p.Equals(f, StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(f + "/", StringComparison.OrdinalIgnoreCase);
    }
}
