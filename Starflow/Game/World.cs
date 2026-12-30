using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// A value that is looked up the first time something asks for it, and kept for the rest of the check.
public struct Late<T>
{
    private T? value;
    private Func<T>? source;
    private bool known;

    public Late(T value) => (this.value, known) = (value, true);
    public Late(Func<T> source) => this.source = source;

    public T Read(T blank)
    {
        if (known) return value!;
        known = true;
        value = source is null ? blank : source();
        source = null;
        return value;
    }
}

// One snapshot. No Dalamud types here, so Eval can be tested. WorldCapture fills it from the game.
// What costs something to read has a Source beside it: it is only read when a card, a value, or a window asks.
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
    private Late<int> companions;
    public int Companions { get => companions.Read(0); init => companions = new(value); }
    public Func<int> CompanionsSource { init => companions = new(value); }
    public bool Alliance { get; init; }
    private int? nearby;
    // Players within the usual distance. Counted when something asks.
    public int Nearby { get => nearby ??= People.Count(p => p.Far <= Starflow.People.RangeUsual); init => nearby = value; }
    private List<string>? nearbyNames;
    public List<string> NearbyNames { get => nearbyNames ??= [.. People.Where(p => p.Far <= Starflow.People.RangeUsual).Select(p => p.Name)]; init => nearbyNames = value; }
    public int LocalHour { get; init; }
    public int LocalMinute { get; init; }
    public int EorzeaHour { get; init; }
    public int EorzeaMinute { get; init; }
    private Late<uint> weatherId;
    public uint WeatherId { get => weatherId.Read(0); init => weatherId = new(value); }
    public Func<uint> WeatherIdSource { init => weatherId = new(value); }
    private Late<string> weather;
    public string Weather { get => weather.Read(string.Empty); init => weather = new(value); }
    public Func<string> WeatherSource { init => weather = new(value); }
    private Late<string> weatherBefore;
    public string WeatherBefore { get => weatherBefore.Read(string.Empty); init => weatherBefore = new(value); }
    public Func<string> WeatherBeforeSource { init => weatherBefore = new(value); }
    private Late<string> weatherNext;
    public string WeatherNext { get => weatherNext.Read(string.Empty); init => weatherNext = new(value); }
    public Func<string> WeatherNextSource { init => weatherNext = new(value); }
    private Late<int> weatherNextMinutes;
    public int WeatherNextMinutes { get => weatherNextMinutes.Read(0); init => weatherNextMinutes = new(value); }
    public Func<int> WeatherNextMinutesSource { init => weatherNextMinutes = new(value); }
    // The weather still to come here, and the minutes until each. Read only when a card wants to know.
    public Func<IReadOnlyList<(string Weather, int Minutes)>>? AheadSource { get; init; }
    private IReadOnlyList<(string Weather, int Minutes)>? ahead;
    public IReadOnlyList<(string Weather, int Minutes)> WeatherAhead => ahead ??= AheadSource?.Invoke() ?? [];
    public long Unix => new DateTimeOffset(Now).ToUnixTimeSeconds();
    private Late<string> mount;
    public string Mount { get => mount.Read(string.Empty); init => mount = new(value); }
    public Func<string> MountSource { init => mount = new(value); }
    // The fashion accessory you have out, such as a parasol.
    private Late<string> accessory;
    public string Accessory { get => accessory.Read(string.Empty); init => accessory = new(value); }
    public Func<string> AccessorySource { init => accessory = new(value); }
    // Players whose target is you, nearest first.
    private List<string>? targeters;
    public List<string> Targeters { get => targeters ??= [.. People.Where(p => p.OnMe).OrderBy(p => p.Far).Select(p => p.Name)]; init => targeters = value; }
    private Late<Address> housing;
    public Address Housing { get => housing.Read(Address.None); init => housing = new(value); }
    public Func<Address> HousingSource { init => housing = new(value); }
    public string OnlineStatus { get; init; } = string.Empty;
    public string Target { get; init; } = "none";
    public string TargetName { get; init; } = string.Empty;
    public string TargetJob { get; init; } = string.Empty;
    public HashSet<string> States { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Places { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    // Your search comment and Party Finder comment, as far as the game has loaded them.
    private Late<string> searchComment;
    public string SearchComment { get => searchComment.Read(string.Empty); init => searchComment = new(value); }
    public Func<string> SearchCommentSource { init => searchComment = new(value); }
    private Late<string> partyFinderComment;
    public string PartyFinderComment { get => partyFinderComment.Read(string.Empty); init => partyFinderComment = new(value); }
    public Func<string> PartyFinderCommentSource { init => partyFinderComment = new(value); }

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

    // Seconds left on a timer, below zero once it ran out, or null when there is none with that name.
    public Func<string, double?>? TimerSource { get; init; }
    public double? TimerLeft(string? name) => TimerSource?.Invoke(name ?? string.Empty);

    // One of the counters in Dailies, or null while it isn't known. Read when a card asks.
    public Func<string, string, int?>? DailySource { get; init; }
    public int? Daily(string key, string? picks) => DailySource?.Invoke(key, picks ?? string.Empty);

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

    // How to look up each state, for a world read from the game. A state nobody asks about is not looked at.
    public IReadOnlyDictionary<string, Func<World, bool>>? StateReaders { get; init; }
    private HashSet<string>? isNot;

    public bool Has(string state)
    {
        if (States.Contains(state)) return true;
        if (StateReaders is null || isNot?.Contains(state) == true) return false;
        if (Places.Contains(state) || (StateReaders.TryGetValue(state, out var look) && look(this)))
        {
            States.Add(state);
            return true;
        }
        (isNot ??= new(StringComparer.OrdinalIgnoreCase)).Add(state);
        return false;
    }

    // Every state that is true. Looks at all of them, so this is for windows, not for the regular check.
    public IEnumerable<string> AllStates() => StateReaders is null ? States : StateReaders.Keys.Concat(Places).Distinct(StringComparer.OrdinalIgnoreCase).Where(Has).ToList();

    // A character is in, or plainly none is. In a loading screen it can be neither for a moment.
    public bool Known => LoggedIn || Has("LoggedOut");
}

public sealed partial class World
{
    private Late<Unit> me;
    public Unit Me { get => me.Read(Unit.None); init => me = new(value); }
    public Func<Unit> MeSource { init => me = new(value); }
    private Late<Unit> targetUnit;
    public Unit TargetUnit { get => targetUnit.Read(Unit.None); init => targetUnit = new(value); }
    public Func<Unit> TargetUnitSource { init => targetUnit = new(value); }
    // Other party members, you left out.
    private Late<List<Unit>> party;
    public List<Unit> Party { get => party.Read([]); init => party = new(value); }
    public Func<List<Unit>> PartySource { init => party = new(value); }
    // Who went down, got back up, or took a big hit in the last two minutes.
    private Late<List<HealthLine>> health;
    public List<HealthLine> Health { get => health.Read([]); init => health = new(value); }
    public Func<List<HealthLine>> HealthSource { init => health = new(value); }
    // The player the flow that is running right now is about. The engine sets it around each card.
    public string About { get; set; } = string.Empty;
    // What you picked on the last Ask a Question card of the flow whose card is running.
    public string Answer { get; set; } = string.Empty;
    // What set off the flow that is running now, piece by piece. For {event}.
    public string[] Said { get; set; } = [];
    private Late<int> enemiesOnMe;
    public int EnemiesOnMe { get => enemiesOnMe.Read(0); init => enemiesOnMe = new(value); }
    public Func<int> EnemiesOnMeSource { init => enemiesOnMe = new(value); }
    // The last hit you took. Followed only while something needs it.
    private Late<(double Ago, int Amount, bool ByPlayer)> hurt;
    private static readonly (double Ago, int Amount, bool ByPlayer) Unhurt = (double.MaxValue, 0, false);
    public Func<(double Ago, int Amount, bool ByPlayer)> HurtSource { init => hurt = new(value); }
    public double HurtAgoSec { get => hurt.Read(Unhurt).Ago; init => hurt = new((value, hurt.Read(Unhurt).Amount, hurt.Read(Unhurt).ByPlayer)); }
    public int HurtAmount { get => hurt.Read(Unhurt).Amount; init => hurt = new((hurt.Read(Unhurt).Ago, value, hurt.Read(Unhurt).ByPlayer)); }
    public bool HurtByPlayer { get => hurt.Read(Unhurt).ByPlayer; init => hurt = new((hurt.Read(Unhurt).Ago, hurt.Read(Unhurt).Amount, value)); }
    private Late<List<ChatLine>> chat;
    public List<ChatLine> Chat { get => chat.Read([]); init => chat = new(value); }
    public Func<List<ChatLine>> ChatSource { init => chat = new(value); }
    // Emotes seen in the last couple of minutes: at you, by you, or by anyone nearby.
    private Late<List<EmoteLine>> emotes;
    public List<EmoteLine> Emotes { get => emotes.Read([]); init => emotes = new(value); }
    public Func<List<EmoteLine>> EmotesSource { init => emotes = new(value); }
    // Abilities seen in the last couple of minutes. Followed only while something needs it.
    private Late<List<AbilityLine>> abilities;
    public List<AbilityLine> Abilities { get => abilities.Read([]); init => abilities = new(value); }
    public Func<List<AbilityLine>> AbilitiesSource { init => abilities = new(value); }
    // Other plugins that report they are in the middle of a run (AutoRetainer, Artisan, vnavmesh, ...).
    private Late<List<string>> busyPlugins;
    public List<string> BusyPlugins { get => busyPlugins.Read([]); init => busyPlugins = new(value); }
    public Func<List<string>> BusyPluginsSource { init => busyPlugins = new(value); }

    // Invites, logins, arrivals, and the like, in the last ten minutes.
    private Late<List<Moment>> happened;
    public List<Moment> Happened { get => happened.Read([]); init => happened = new(value); }
    public Func<List<Moment>> HappenedSource { init => happened = new(value); }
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
    // How Many Times and In Order: where the count is, and whether a section with one of them holds.
    public Func<Card, (bool On, string Say)?>? StepOf { get; set; }
    public Func<FlowItem, Section, bool?>? Stepped { get; set; }
    // Cards you asked to count as true for a minute, to see what happens. The engine sets it.
    public Func<Card, bool>? Pretend { get; set; }
    // Whether a flow or a folder is running, and whether it is switched on. Null when there is no such flow. The engine sets it.
    public Func<string, (bool Running, bool On)?>? FlowState { get; set; }
    public System.Numerics.Vector3 At { get; init; }
    public System.Numerics.Vector3? TargetAt { get; init; }
    // Every other player the game has loaded, at any distance.
    private Late<List<Person>> everyone;
    public List<Person> People { get => everyone.Read([]); init => everyone = new(value); }
    public Func<List<Person>> PeopleSource { init => everyone = new(value); }
    // Home worlds seen in chat, by name.
    public IReadOnlyDictionary<string, string> Worlds { get; init; } = new Dictionary<string, string>();
    // The named part of the zone you are in, and the smaller one inside it.
    private Late<string> area;
    public string Area { get => area.Read(string.Empty); init => area = new(value); }
    public Func<string> AreaSource { init => area = new(value); }
    private Late<string> subArea;
    public string SubArea { get => subArea.Read(string.Empty); init => subArea = new(value); }
    public Func<string> SubAreaSource { init => subArea = new(value); }
    private Late<string> minion;
    public string Minion { get => minion.Read(string.Empty); init => minion = new(value); }
    public Func<string> MinionSource { init => minion = new(value); }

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
