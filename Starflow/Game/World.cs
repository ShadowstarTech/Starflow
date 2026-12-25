using System;
using System.Collections.Generic;

namespace Starflow;

// One snapshot. No Dalamud types here, so Eval can be tested. WorldCapture fills it from the game.
public sealed partial class World
{
    public DateTime Now { get; init; } = DateTime.Now;
    public bool LoggedIn { get; init; }
    public uint TerritoryId { get; init; }
    public string TerritoryName { get; init; } = string.Empty;
    public string RegionName { get; init; } = string.Empty;
    public string WorldName { get; init; } = string.Empty;
    public string DataCenterName { get; init; } = string.Empty;
    public string HomeWorldName { get; init; } = string.Empty;
    // 1 Japan, 2 North America, 3 Europe, 4 Oceania, as the game numbers them.
    public int HomeRegion { get; init; }
    public string JobAbbr { get; init; } = string.Empty;
    public string JobName { get; init; } = string.Empty;
    public string CharacterName { get; init; } = string.Empty;
    // First Last@HomeWorld, the form the Character card and its picker use.
    public string CharacterKey => CharacterName.Length == 0 ? string.Empty : HomeWorldName.Length == 0 ? CharacterName : CharacterName + "@" + HomeWorldName;
    public string DutyName { get; init; } = string.Empty;
    public uint DutyId { get; init; }
    public string Role { get; init; } = string.Empty;
    // Which kind of DPS, blank for the other roles.
    public string RoleType { get; init; } = string.Empty;
    public int Level { get; init; }
    public int PartySize { get; init; }
    // Chocobo companion and summoned pet, which the party list does not count.
    public int Companions { get; init; }
    public bool Alliance { get; init; }
    public int Nearby { get; init; }
    public List<string> NearbyNames { get; init; } = [];
    public int LocalHour { get; init; }
    public int LocalMinute { get; init; }
    public int EorzeaHour { get; init; }
    public int EorzeaMinute { get; init; }
    public uint WeatherId { get; init; }
    public string Weather { get; init; } = string.Empty;
    public string WeatherBefore { get; init; } = string.Empty;
    public string WeatherNext { get; init; } = string.Empty;
    public int WeatherNextMinutes { get; init; }
    // The weather still to come here, and the minutes until each. Read only when a card wants to know.
    public Func<IReadOnlyList<(string Weather, int Minutes)>>? AheadSource { get; init; }
    private IReadOnlyList<(string Weather, int Minutes)>? ahead;
    public IReadOnlyList<(string Weather, int Minutes)> WeatherAhead => ahead ??= AheadSource?.Invoke() ?? [];
    public long Unix => new DateTimeOffset(Now).ToUnixTimeSeconds();
    public string Mount { get; init; } = string.Empty;
    // The fashion accessory you have out, such as a parasol.
    public string Accessory { get; init; } = string.Empty;
    // Players whose target is you, nearest first.
    public List<string> Targeters { get; init; } = [];
    public Address Housing { get; init; } = Address.None;
    public string OnlineStatus { get; init; } = string.Empty;
    public string Target { get; init; } = "none";
    public string TargetName { get; init; } = string.Empty;
    public string TargetJob { get; init; } = string.Empty;
    public HashSet<string> States { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Places { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    // Your search comment and Party Finder comment, as far as the game has loaded them.
    public string SearchComment { get; init; } = string.Empty;
    public string PartyFinderComment { get; init; } = string.Empty;

    // What Set Value cards have remembered.
    public IReadOnlyList<SavedValue> Saved { get; init; } = [];
    public string SavedText(string? name) => SavedValues.Find(Saved, name, CharacterKey)?.Value ?? string.Empty;

    // Moodles on you, or null when that plugin is not answering. Only asked when a card or token wants to know.
    public Func<IReadOnlyList<MoodleInfo>?>? MoodleSource { get; init; }
    private bool moodlesRead;
    private IReadOnlyList<MoodleInfo>? moodles;
    public IReadOnlyList<MoodleInfo>? Moodles
    {
        get
        {
            if (moodlesRead) return moodles;
            moodlesRead = true;
            return moodles = MoodleSource?.Invoke();
        }
    }

    // Your bags and gear, or null before the game has loaded them. Read only when a card or token wants to know.
    public Func<Belongings?>? BelongingsSource { get; init; }
    private bool belongingsRead;
    private Belongings? belongings;
    public Belongings? Belongings
    {
        get
        {
            if (belongingsRead) return belongings;
            belongingsRead = true;
            return belongings = BelongingsSource?.Invoke();
        }
    }

    // The game's open windows. Only read when a card or the editor wants to know, once per check.
    public Func<GameWindows>? WindowSource { get; init; }
    private GameWindows? windows;
    public GameWindows Windows => windows ??= WindowSource?.Invoke() ?? GameWindows.None;

    public string Group => Match.GroupBand(PartySize, Alliance || Places.Contains("Alliance"));

    public string Account =>
        WorldName.Length == 0 || HomeWorldName.Length == 0 ? string.Empty
        : WorldName.Equals(HomeWorldName, StringComparison.OrdinalIgnoreCase) ? "home" : "visiting";

    public string Line()
    {
        if (!LoggedIn)
        {
            return Has("CharacterSelect") ? "Not logged in · Character select"
                : Has("CharacterCreation") ? "Not logged in · Character creation"
                : Has("TitleScreen") ? "Not logged in · Title screen" : "Not logged in";
        }
        var place = PrimaryPlace();
        var visit = Account == "visiting" ? $" (home {HomeWorldName})" : string.Empty;
        var house = Housing.InWard ? " · " + Housing.Line() : string.Empty;
        var weather = Weather.Length > 0 ? " · " + Weather : string.Empty;
        return $"{JobAbbr} {Level} · {Group} · {place} · {WorldName}{visit} · {TerritoryName}{house} · ET {EorzeaHour:00}:{EorzeaMinute:00}{weather} · {OnlineStatus}";
    }

    public string PrimaryPlace()
    {
        foreach (var key in new[] { "Dungeon", "Trial", "Raid", "Alliance", "PvP", "DeepDungeon", "Housing", "Town", "Inn", "GoldSaucer", "Field", "Overworld" })
        {
            if (Places.Contains(key)) return key;
        }
        return "Overworld";
    }

    public bool Has(string state) => States.Contains(state);

    // A character is in, or plainly none is. In a loading screen it can be neither for a moment.
    public bool Known => LoggedIn || Has("LoggedOut");
}

public sealed partial class World
{
    public Unit Me { get; init; } = Unit.None;
    public Unit TargetUnit { get; init; } = Unit.None;
    // Other party members, you left out.
    public List<Unit> Party { get; init; } = [];
    // Who went down, got back up, or took a big hit in the last two minutes.
    public List<HealthLine> Health { get; init; } = [];
    // The player the flow that is running right now is about. The engine sets it around each card.
    public string About { get; set; } = string.Empty;
    public int EnemiesOnMe { get; init; }
    public double HurtAgoSec { get; init; } = double.MaxValue;
    public int HurtAmount { get; init; }
    public bool HurtByPlayer { get; init; }
    public List<ChatLine> Chat { get; init; } = [];
    // Emotes seen in the last couple of minutes: at you, by you, or by anyone nearby.
    public List<EmoteLine> Emotes { get; init; } = [];
    // Other plugins that report they are in the middle of a run (AutoRetainer, Artisan, vnavmesh, ...).
    public List<string> BusyPlugins { get; init; } = [];

    // Invites, logins, arrivals, and the like, in the last ten minutes.
    public List<Moment> Happened { get; init; } = [];
    // Tells that came while you were Away or the game was behind another window, and who sent them.
    public int MissedTells { get; init; }
    public List<string> MissedFrom { get; init; } = [];
    // Player commendations in all.
    public int Commends { get; init; }

    public Moment? Last(string kind, string? what = null)
    {
        Moment? newest = null;
        foreach (var moment in Happened)
        {
            if (moment.Kind == kind && (what is null || moment.What == what) && (newest is null || moment.AgeSec <= newest.AgeSec)) newest = moment;
        }
        return newest;
    }

    public EmoteLine? LastEmoteOnMe
    {
        get
        {
            EmoteLine? newest = null;
            foreach (var line in Emotes)
            {
                if (line.OnMe && !line.ByMe && (newest is null || line.AgeSec < newest.AgeSec)) newest = line;
            }
            return newest;
        }
    }

    public int PartyDown
    {
        get
        {
            var count = Me.Down ? 1 : 0;
            foreach (var unit in Party)
            {
                if (unit.Down) count++;
            }
            return count;
        }
    }

    // True while a flow that is on is checked again, so its distances get a little more room.
    public bool Loose { get; set; }
    // How the last roll of a Chance card went, or null before the first. The engine keeps them.
    public Func<Card, bool?>? Rolled { get; set; }
    // Cards you asked to count as true for a minute, to see what happens. The engine sets it.
    public Func<Card, bool>? Pretend { get; set; }
    // Whether a flow or a folder is running, and whether it is switched on. Null when there is no such flow. The engine sets it.
    public Func<string, (bool Running, bool On)?>? FlowState { get; set; }
    public System.Numerics.Vector3 At { get; init; }
    public System.Numerics.Vector3? TargetAt { get; init; }
    // Every other player the game has loaded, at any distance.
    public List<Person> People { get; init; } = [];
    // Home worlds seen in chat, by name.
    public IReadOnlyDictionary<string, string> Worlds { get; init; } = new Dictionary<string, string>();
    // The named part of the zone you are in, and the smaller one inside it.
    public string Area { get; init; } = string.Empty;
    public string SubArea { get; init; } = string.Empty;
    public string Minion { get; init; } = string.Empty;

    // Read only when a card or token wants to know.
    public Func<IReadOnlyList<Thing>>? ThingSource { get; init; }
    private IReadOnlyList<Thing>? things;
    public IReadOnlyList<Thing> Things => things ??= ThingSource?.Invoke() ?? [];
    public Func<IReadOnlyList<FishingHole>>? FishingSource { get; init; }
    private IReadOnlyList<FishingHole>? fishingHoles;
    public IReadOnlyList<FishingHole> FishingHoles => fishingHoles ??= FishingSource?.Invoke() ?? [];

    // The latest line from someone else.
    public ChatLine? LastChat => LatestChat(null);
    public ChatLine? LastTell => LatestChat("tell");

    private ChatLine? LatestChat(string? channel)
    {
        ChatLine? newest = null;
        foreach (var line in Chat)
        {
            if (!line.Mine && (channel is null || line.Channel == channel) && (newest is null || line.AgeSec < newest.AgeSec)) newest = line;
        }
        return newest;
    }
}

// One emote Starflow saw. Name is the emote as the game names it; Command is its text command without the slash.
public sealed record EmoteLine(string Name, string Command, string Who, bool OnMe, bool ByMe, double AgeSec);
