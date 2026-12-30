using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace Starflow;

public sealed partial class World
{
    public static World Capture()
    {
        try
        {
            return Plugin.ClientState.IsLoggedIn ? CaptureCore() : CaptureLoggedOut();
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Snapshot failed");
            return new World();
        }
    }

    // How each state is looked up. Has asks only for the ones something wants to know.
    private static readonly Dictionary<string, Func<World, bool>> Readers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LoggedIn"] = w => w.LoggedIn,
        ["InCombat"] = _ => Flag(ConditionFlag.InCombat),
        ["InDuty"] = _ => Duty(),
        ["DutyReady"] = _ => Flag(ConditionFlag.WaitingForDuty) || Flag(ConditionFlag.WaitingForDutyFinder),
        ["InQueue"] = _ => Flag(ConditionFlag.InDutyQueue),
        ["Cutscene"] = _ => (Flag(ConditionFlag.WatchingCutscene) && !Plugin.ClientState.IsGPosing) || Flag(ConditionFlag.WatchingCutscene78) || Flag(ConditionFlag.OccupiedInCutSceneEvent),
        ["Mounted"] = _ => Flag(ConditionFlag.Mounted) || Flag(ConditionFlag.RidingPillion),
        ["Flying"] = _ => Flag(ConditionFlag.InFlight),
        ["Swimming"] = _ => Flag(ConditionFlag.Swimming),
        ["Diving"] = _ => Flag(ConditionFlag.Diving),
        ["Crafting"] = _ => Flag(ConditionFlag.Crafting) || Flag(ConditionFlag.ExecutingCraftingAction) || Flag(ConditionFlag.PreparingToCraft),
        ["Gathering"] = _ => Flag(ConditionFlag.Gathering) || Flag(ConditionFlag.ExecutingGatheringAction),
        ["Dead"] = _ => Flag(ConditionFlag.Unconscious),
        ["Occupied"] = _ => Flag(ConditionFlag.Occupied) || Flag(ConditionFlag.Occupied30) || Flag(ConditionFlag.Occupied33) || Flag(ConditionFlag.Occupied38) || Flag(ConditionFlag.Occupied39),
        ["BetweenAreas"] = _ => Flag(ConditionFlag.BetweenAreas) || Flag(ConditionFlag.BetweenAreas51),
        ["Casting"] = _ => Flag(ConditionFlag.Casting) || Flag(ConditionFlag.Casting87),
        ["Fishing"] = _ => Flag(ConditionFlag.Fishing),
        ["PvP"] = _ => Flag(ConditionFlag.PvPDisplayActive),
        ["Housing"] = _ => Flag(ConditionFlag.UsingHousingFunctions),
        ["WeaponDrawn"] = _ => You()?.StatusFlags.HasFlag(StatusFlags.WeaponOut) == true,
        ["InParty"] = w => w.PartySize > 1,
        ["PartyLeader"] = w => w.PartySize > 1 && LeadsParty(You()),
        ["Background"] = _ => GameWatch.InBackground(),
        ["HasTarget"] = _ => Plugin.TargetManager.Target is not null,
        ["Emoting"] = _ => Flag(ConditionFlag.Emoting),
        ["Accessory"] = w => w.Accessory.Length > 0,
        ["Targeted"] = w => w.Targeters.Count > 0,
        ["Performing"] = _ => Flag(ConditionFlag.Performing),
        ["Trade"] = _ => Flag(ConditionFlag.TradeOpen),
        ["RolePlaying"] = _ => Flag(ConditionFlag.RolePlaying),
        ["Sitting"] = _ => Flag(ConditionFlag.InThatPosition),
        ["Talking"] = _ => Flag(ConditionFlag.OccupiedInEvent) || Flag(ConditionFlag.OccupiedInQuestEvent),
        ["DeepDungeon"] = _ => Flag(ConditionFlag.InDeepDungeon),
        ["PluginBusy"] = w => w.BusyPlugins.Count > 0,
        ["GPose"] = _ => Plugin.ClientState.IsGPosing,
        ["BuildMode"] = _ => Flag(ConditionFlag.UsingHousingFunctions) || Safe(PlacingFurniture, false, "Build mode"),
        ["IdleCamera"] = _ => Safe(() => GameMain.IsInIdleCam(), false, "The idle camera"),
        ["FirstPerson"] = _ => Safe(InFirstPerson, false, "The camera"),
        ["HudHidden"] = _ => Plugin.GameGui.GameUiHidden,
        ["Typing"] = _ => Safe(IsTyping, false, "The text cursor"),
        ["Walking"] = _ => Safe(IsWalkMode, false, "Walk mode"),
        ["AutoRun"] = _ => Safe(() => InputManager.IsAutoRunning(), false, "Auto-run"),
        ["EditingPortrait"] = _ => Flag(ConditionFlag.EditingPortrait),
        ["StrategyBoard"] = _ => Flag(ConditionFlag.EditingStrategyBoard),
        ["DutyRecorder"] = _ => Flag(ConditionFlag.DutyRecorderPlayback),
        ["PartyFinder"] = _ => Flag(ConditionFlag.RecruitingWorldOnly) || Safe(IsRecruiting, false, "The Party Finder listing"),
        ["Melding"] = _ => Flag(ConditionFlag.MeldingMateria),
        ["Carrying"] = _ => Flag(ConditionFlag.CarryingObject) || Flag(ConditionFlag.CarryingItem),
        ["SummoningBell"] = _ => Flag(ConditionFlag.OccupiedSummoningBell),
        ["Passenger"] = _ => Flag(ConditionFlag.RidingPillion),
        ["Jumping"] = _ => Flag(ConditionFlag.Jumping) || Flag(ConditionFlag.Jumping61),
        ["WorldVisit"] = _ => Flag(ConditionFlag.ReadyingVisitOtherWorld) || Flag(ConditionFlag.WaitingToVisitOtherWorld),
        ["Stealthed"] = _ => Flag(ConditionFlag.Stealthed),
        ["Transformed"] = _ => Flag(ConditionFlag.Transformed),
        ["Disguised"] = _ => Flag(ConditionFlag.Disguised),
        ["DuelingArea"] = _ => Flag(ConditionFlag.InDuelingArea),
        ["ChocoboRacing"] = _ => Flag(ConditionFlag.ChocoboRacing),
        ["Verminion"] = _ => Flag(ConditionFlag.PlayingLordOfVerminion),
        ["MiniGame"] = _ => Flag(ConditionFlag.PlayingMiniGame),
    };

    // The character is asked for again at each read: a value can be read a moment after the check it belongs to.
    private static Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter? You() => Plugin.ObjectTable.LocalPlayer;
    private static Dalamud.Game.ClientState.Objects.Types.ICharacter? TargetCharacter() => Plugin.TargetManager.Target as Dalamud.Game.ClientState.Objects.Types.ICharacter;

    // The zone you are in, looked up once per zone.
    private sealed record Zone(uint Id, TerritoryType? Row, HashSet<string> Places, string Name, string Region, string Duty, uint DutyId);
    private static Zone? zone;

    private static Zone ZoneOf(uint id)
    {
        if (zone?.Id == id) return zone;
        var row = Plugin.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(id);
        return zone = new Zone(id, row, PlacesOf(row?.TerritoryIntendedUse.RowId ?? 0), row?.PlaceName.ValueNullable?.Name.ToString() ?? id.ToString(),
            row?.PlaceNameRegion.ValueNullable?.Name.ToString() ?? string.Empty, row?.ContentFinderCondition.ValueNullable?.Name.ToString() ?? string.Empty,
            row?.ContentFinderCondition.RowId ?? 0);
    }

    private static World CaptureCore()
    {
        var player = You();
        var logged = Plugin.ClientState.IsLoggedIn && player is not null;
        var job = player?.ClassJob.ValueNullable;
        var world = player?.CurrentWorld.ValueNullable;
        var home = player?.HomeWorld.ValueNullable;
        var here = ZoneOf(Plugin.ClientState.TerritoryType);
        // The party list leaves out a cross-world party that is not in a duty.
        var party = Math.Max(Plugin.PartyList.Length, InfoProxyCrossRealm.IsCrossRealmParty() ? InfoProxyCrossRealm.GetPartyMemberCount() : 0);
        var now = DateTime.Now;
        var eorzeaSeconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 144 / 7 / 1000;
        var name = player?.Name.TextValue ?? string.Empty;
        var homeName = home?.Name.ToString() ?? string.Empty;
        var worldName = world?.Name.ToString() ?? string.Empty;
        var moving = Flag(ConditionFlag.BetweenAreas) || Flag(ConditionFlag.BetweenAreas51);
        var inDuty = Duty();
        var role = RoleOf(job?.Abbreviation.ToString() ?? string.Empty, job?.Role ?? 0);
        var target = Plugin.TargetManager.Target;
        if (logged) GameWatch.Moments.At($"{name}@{homeName}", worldName, here.Id, here.Name, moving, DateTime.UtcNow);

        var found = new World
        {
            Now = now,
            LoggedIn = logged,
            TerritoryId = here.Id,
            TerritoryName = here.Name,
            RegionName = here.Region,
            WorldName = worldName,
            DataCenterName = world?.DataCenter.ValueNullable?.Name.ToString() ?? string.Empty,
            HomeWorldName = homeName,
            HomeRegion = (int)(home?.DataCenter.ValueNullable?.Region.RowId ?? 0),
            JobAbbr = job?.Abbreviation.ToString() ?? string.Empty,
            JobName = Title(job?.Name.ToString() ?? string.Empty),
            CharacterName = name,
            DutyName = inDuty ? here.Duty : string.Empty,
            DutyId = inDuty ? here.DutyId : 0,
            Role = role,
            RoleType = Catalog.RoleType(role, job?.Role ?? 0, job?.PrimaryStat ?? 0),
            Level = player?.Level ?? 0,
            PartySize = party <= 0 ? (logged ? 1 : 0) : party,
            CompanionsSource = CountCompanions,
            Alliance = Plugin.PartyList.IsAlliance,
            PeopleSource = () => Safe(() => ReadPeople(You()), [], "Players around you"),
            At = player?.Position ?? default,
            TargetAt = target?.Position,
            AreaSource = () => ReadArea().Area,
            SubAreaSource = () => ReadArea().SubArea,
            MinionSource = () => Safe(() => OwnedThing.Minions.Name(OwnedThing.Minions.Out()), string.Empty, "Your minion"),
            ThingSource = ReadThings,
            FishingSource = ReadFishing,
            Worlds = ChatWatch.HomeWorlds,
            LocalHour = now.Hour,
            LocalMinute = now.Minute,
            EorzeaHour = (int)(eorzeaSeconds / 3600 % 24),
            EorzeaMinute = (int)(eorzeaSeconds / 60 % 60),
            WeatherIdSource = () => ReadWeather().Id,
            WeatherSource = () => ReadWeather().Name,
            WeatherBeforeSource = () => ReadForecast(here).Before,
            WeatherNextSource = () => ReadForecast(here).Next,
            WeatherNextMinutesSource = () => ReadForecast(here).NextMinutes,
            AheadSource = () => Safe(() => ReadAhead(here.Row), [], "The forecast"),
            TimerSource = name => Timers.Left(Plugin.Instance.Configuration.Timers, name, DateTime.UtcNow),
            DailySource = logged ? (key, picks) => Safe(() => DailyReader.Read(key, picks), null, "Dailies") : null,
            BelongingsSource = logged ? () => Safe(ReadBelongings, null, "Your bags") : null,
            MountSource = () => ReadMount(You()?.Address ?? IntPtr.Zero),
            AccessorySource = () => ReadAccessory(You()?.Address ?? IntPtr.Zero),
            HousingSource = () => HousingReader.Read(here.Id),
            OnlineStatus = player?.OnlineStatus.ValueNullable?.Name.ToString() ?? string.Empty,
            Target = TargetOf(),
            TargetName = target?.Name.TextValue ?? string.Empty,
            TargetJob = (target as Dalamud.Game.ClientState.Objects.Types.ICharacter)?.ClassJob.ValueNullable?.Abbreviation.ToString() ?? string.Empty,
            StateReaders = Readers,
            Places = here.Places,
            MeSource = () => UnitOf(You()),
            TargetUnitSource = () => UnitOf(TargetCharacter()),
            PartySource = () => PartyUnits(You()?.EntityId ?? 0),
            HealthSource = () => Watch.Recent(DateTime.UtcNow),
            EnemiesOnMeSource = () => EnemiesOn(You()),
            ChatSource = ChatWatch.Recent,
            EmotesSource = EmoteWatch.Recent,
            AbilitiesSource = AbilityWatch.Recent,
            BusyPluginsSource = Bridges.Busy,
            HappenedSource = () => GameWatch.Moments.Recent(DateTime.UtcNow),
            MissedTells = GameWatch.Moments.MissedTells,
            MissedFrom = GameWatch.Moments.MissedTells == 0 ? [] : [.. GameWatch.Moments.MissedFrom],
            Commends = Plugin.PlayerState.PlayerCommendations,
            SearchCommentSource = () => logged ? ReadSearchComment() : string.Empty,
            WindowSource = logged ? () => Safe(ReadWindows, GameWindows.None, "The open windows") : null,
            PartyFinderCommentSource = () => logged ? PartyFinder.Comment() : string.Empty,
            Saved = Plugin.Instance.Configuration.Saved,
            Venue = Plugin.Instance.Configuration.Venue,
            MoodleSource = logged ? Bridges.MyMoodles : null,
            HurtSource = () => lastHurt,
        };
        if (logged) Follow(found, moving);
        return found;
    }

    // How long it takes to look at everything at once. The self-check compares a normal check with it.
    internal static double ReadAllMs()
    {
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        var w = Capture();
        _ = w.AllStates();
        _ = (w.People, w.Targeters, w.Me, w.TargetUnit, w.Party, w.Health, w.EnemiesOnMe, w.Chat, w.Emotes, w.Abilities, w.Happened);
        _ = (w.Area, w.SubArea, w.Minion, w.Mount, w.Accessory, w.Housing, w.Weather, w.WeatherBefore, w.SearchComment, w.PartyFinderComment, w.Companions);
        return System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }

    // Things that only show as a change from the check before. Each is followed only while a flow that is on uses it,
    // or while Starflow's own window is open.
    internal static Tracks Follows { get; set; }

    private static void Follow(World world, bool moving)
    {
        var at = DateTime.UtcNow;
        GameWatch.Moments.Commends(world.Commends, at);
        if ((Follows & Tracks.Friends) != 0) GameWatch.Friends();
        var pvp = (Follows & (Tracks.Hurt | Tracks.Health)) != 0 && world.Has("PvP");
        if ((Follows & Tracks.Hurt) != 0) lastHurt = TrackHurt(world.Me, pvp);
        else lastHp = -1;
        if ((Follows & Tracks.Moodles) == 0) Bridges.RestMoodles();
        else if (!moving) Bridges.FollowMoodles(GameWatch.Moments, at);
        if ((Follows & Tracks.Sync) != 0) Bridges.FollowSync(GameWatch.Moments, at);
        if ((Follows & Tracks.Health) != 0 && !moving) Watch.See(Pulses(world.Me, world.People, world.TerritoryId, pvp), at);
    }

    private static unsafe string ReadSearchComment()
    {
        var detail = InfoProxyDetail.Instance();
        return detail is null ? string.Empty : detail->SearchComment.ToString();
    }

    // Rows in the game's OnlineStatus sheet.
    private const uint BusyStatus = 12;
    private const uint AwayStatus = 17;

    // Set to Away or Busy, or the game is behind another window.
    internal static bool IsAway() => GameWatch.InBackground() || You()?.OnlineStatus.RowId is BusyStatus or AwayStatus;

    private static bool LeadsParty(Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter? player)
    {
        if (InfoProxyCrossRealm.IsCrossRealmParty()) return InfoProxyCrossRealm.IsLocalPlayerPartyLeader();
        var index = (int)Plugin.PartyList.PartyLeaderIndex;
        return player is not null && index >= 0 && index < Plugin.PartyList.Length && Plugin.PartyList[index]?.EntityId == player.EntityId;
    }

    private static bool Flag(ConditionFlag flag) => Plugin.Condition[flag];

    private static string Title(string name) =>
        name.Length == 0 ? name : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);

    // The chocobo companion and a summoned pet. The party list leaves both out.
    private static int CountCompanions()
    {
        try
        {
            var count = 0;
            if (Plugin.BuddyList.CompanionBuddy is not null) count++;
            if (Plugin.BuddyList.PetBuddy is not null) count++;
            return count;
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Buddy read failed");
            return 0;
        }
    }

    // The window before this one and the next, from the territory's weather rate table.
    private static (uint Zone, long Window, string Before, string Next) forecast;

    private static (string Before, string Next, int NextMinutes) ReadForecast(Zone here)
    {
        try
        {
            if (here.Row is not { } territory) return (string.Empty, string.Empty, 0);
            var rate = territory.WeatherRate.ValueNullable;
            if (rate is null) return (string.Empty, string.Empty, 0);
            var unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var start = Forecast.WindowStart(unix);
            string At(long when)
            {
                var weathers = rate.Value.Weather;
                var rates = new byte[rate.Value.Rate.Count];
                for (var i = 0; i < rates.Length; i++) rates[i] = rate.Value.Rate[i];
                var slot = Forecast.Pick(Forecast.Chance(when), rates);
                return slot < 0 || slot >= weathers.Count ? string.Empty : weathers[slot].ValueNullable?.Name.ToString() ?? string.Empty;
            }
            var minutes = (int)Math.Ceiling((start + Forecast.WindowSeconds - unix) / 60.0);
            if (forecast.Zone != here.Id || forecast.Window != start) forecast = (here.Id, start, At(start - Forecast.WindowSeconds), At(start + Forecast.WindowSeconds));
            return (forecast.Before, forecast.Next, minutes);
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Forecast failed");
            return (string.Empty, string.Empty, 0);
        }
    }

    private static bool Duty() =>
        (Flag(ConditionFlag.BoundByDuty) || Flag(ConditionFlag.BoundByDuty56) || Flag(ConditionFlag.BoundByDuty95))
        && !Flag(ConditionFlag.BetweenAreas)
        && !Flag(ConditionFlag.BetweenAreas51)
        && !Flag(ConditionFlag.OccupiedInCutSceneEvent);

    private static (uint Id, string Name) ReadWeather()
    {
        try
        {
            unsafe
            {
                var manager = WeatherManager.Instance();
                if (manager == null) return (0, string.Empty);
                uint id = manager->GetCurrentWeather();
                var row = Plugin.DataManager.GetExcelSheet<Weather>().GetRowOrDefault(id);
                var name = row?.Name.ToString() ?? string.Empty;
                return (id, name.Length > 0 ? name : id == 0 ? string.Empty : id.ToString());
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Weather read failed");
            return (0, string.Empty);
        }
    }

    private static string ReadMount(IntPtr address)
    {
        if (address == IntPtr.Zero || !Flag(ConditionFlag.Mounted)) return string.Empty;
        try
        {
            unsafe
            {
                var character = (GameCharacter*)address;
                uint id = character->Mount.MountId;
                if (id == 0) return string.Empty;
                var row = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Mount>().GetRowOrDefault(id);
                var name = row?.Singular.ToString() ?? string.Empty;
                return name.Length > 0 ? name : id.ToString();
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Mount read failed");
            return string.Empty;
        }
    }

    // Parasols and the other fashion accessories.
    private static string ReadAccessory(IntPtr address)
    {
        if (address == IntPtr.Zero) return string.Empty;
        try
        {
            unsafe
            {
                var character = (GameCharacter*)address;
                uint id = character->OrnamentData.OrnamentId;
                if (id == 0) return string.Empty;
                var row = Plugin.DataManager.GetExcelSheet<Ornament>().GetRowOrDefault(id);
                var name = row?.Singular.ToString() ?? string.Empty;
                return name.Length > 0 ? Title(name) : id.ToString();
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Accessory read failed");
            return string.Empty;
        }
    }

    private static string TargetOf()
    {
        var t = Plugin.TargetManager.Target;
        if (t is null) return "none";
        return t.ObjectKind switch
        {
            ObjectKind.Pc => "player",
            ObjectKind.BattleNpc or ObjectKind.EventNpc or ObjectKind.Companion or ObjectKind.Retainer => "npc",
            _ => "any",
        };
    }

    internal static string RoleOf(string abbr, int role)
    {
        if (abbr is "CRP" or "BSM" or "ARM" or "GSM" or "LTW" or "WVR" or "ALC" or "CUL") return "Crafter";
        if (abbr is "MIN" or "BTN" or "FSH") return "Gatherer";
        return role switch
        {
            1 => "Tank",
            4 => "Healer",
            2 or 3 => "DPS",
            _ => string.Empty,
        };
    }

    internal static HashSet<string> PlacesOf(uint use)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        switch (use)
        {
            case 0: set.Add("Town"); set.Add("Sanctuary"); break;
            case 1: set.Add("Overworld"); break;
            case 2: set.Add("Inn"); set.Add("Indoor"); set.Add("Sanctuary"); break;
            case 3 or 4 or 7 or 57 or 58: set.Add("Dungeon"); break;
            case 8: set.Add("Alliance"); break;
            case 10: set.Add("Trial"); break;
            case 13: set.Add("Housing"); set.Add("Sanctuary"); break;
            case 14: set.Add("Housing"); set.Add("Indoor"); set.Add("Sanctuary"); break;
            case 16 or 17 or 36: set.Add("Raid"); break;
            case 18 or 28 or 37: set.Add("PvP"); break;
            case 23: set.Add("GoldSaucer"); break;
            case 31: set.Add("DeepDungeon"); break;
            case 41 or 47 or 48 or 60 or 61: set.Add("Field"); break;
            case 49: set.Add("Sanctuary"); break;
        }
        return set;
    }
}

public sealed partial class World
{
    private static int lastHp = -1;
    private static int lastMaxHp;
    private static DateTime hurtAt = DateTime.MinValue;
    private static int hurtAmount;
    private static bool hurtByPlayer;
    private static (double Ago, int Amount, bool ByPlayer) lastHurt = (double.MaxValue, 0, false);

    private static Unit UnitOf(Dalamud.Game.ClientState.Objects.Types.ICharacter? c)
    {
        if (c is null) return Unit.None;
        try
        {
            var (effects, left) = EffectsOf((c as Dalamud.Game.ClientState.Objects.Types.IBattleChara)?.StatusList);
            return new Unit
            {
                Name = c.Name.TextValue,
                Hp = (int)c.CurrentHp,
                MaxHp = (int)c.MaxHp,
                Mp = (int)c.CurrentMp,
                MaxMp = (int)c.MaxMp,
                Gp = (int)c.CurrentGp,
                MaxGp = (int)c.MaxGp,
                Cp = (int)c.CurrentCp,
                MaxCp = (int)c.MaxCp,
                Effects = effects,
                Left = left,
            };
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Unit read failed");
            return Unit.None;
        }
    }

    private static List<Unit> PartyUnits(uint self)
    {
        var list = new List<Unit>();
        try
        {
            foreach (var member in Plugin.PartyList)
            {
                if (member is null || member.EntityId == self) continue;
                var (effects, left) = EffectsOf(member.Statuses);
                list.Add(new Unit
                {
                    Name = member.Name.TextValue,
                    Hp = (int)member.CurrentHP,
                    MaxHp = (int)member.MaxHP,
                    Mp = (int)member.CurrentMP,
                    MaxMp = (int)member.MaxMP,
                    Effects = effects,
                    Left = left,
                });
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Party read failed");
        }
        return list;
    }

    private static readonly HealthWatch Watch = new();

    // Everyone whose health is watched: you, the party members in this zone, and the players around you. In PvP only
    // you and your party, so nobody gets told how the other side is doing.
    private static List<Pulse> Pulses(Unit me, List<Person> people, uint zone, bool pvp)
    {
        var list = new List<Pulse>();
        if (me.Present) list.Add(new Pulse(me.Name, "me", me.Hp, me.MaxHp));
        var party = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var member in Plugin.PartyList)
            {
                if (member is null || member.Territory.RowId != zone) continue;
                var name = member.Name.TextValue;
                if (name.Length == 0 || name == me.Name || !party.Add(name)) continue;
                list.Add(new Pulse(name, "party", (int)member.CurrentHP, (int)member.MaxHP));
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Party health could not be read");
        }
        if (pvp) return list;
        foreach (var person in people)
            if (!party.Contains(person.Name)) list.Add(new Pulse(person.Key, "near", person.Hp, person.MaxHp));
        return list;
    }

    // Enemies, and hostile players in PvP, whose target is you.
    private static int EnemiesOn(Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter? player)
    {
        if (player is null) return 0;
        var count = 0;
        try
        {
            foreach (var obj in Plugin.ObjectTable)
            {
                if (obj is not Dalamud.Game.ClientState.Objects.Types.IBattleChara chara || chara.EntityId == player.EntityId) continue;
                if (chara.TargetObjectId != player.GameObjectId || chara.CurrentHp == 0) continue;
                var hostile = obj is Dalamud.Game.ClientState.Objects.Types.IBattleNpc npc
                    ? npc.BattleNpcKind == BattleNpcSubKind.Combatant
                    : (chara.StatusFlags & StatusFlags.Hostile) != 0;
                if (hostile) count++;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Enmity read failed");
        }
        return count;
    }

    // An HP drop since the last check counts as damage. A max HP change (level sync, zoning) does not.
    private static (double Ago, int Amount, bool ByPlayer) TrackHurt(Unit me, bool pvp)
    {
        var now = DateTime.UtcNow;
        if (!me.Present)
        {
            lastHp = -1;
            return (double.MaxValue, 0, false);
        }
        // The combat log says who hit you. Without it, only PvP lets players hurt you.
        var logged = now - ChatWatch.HurtAt < TimeSpan.FromSeconds(2);
        if (lastHp >= 0 && me.MaxHp == lastMaxHp && me.Hp < lastHp)
        {
            hurtAt = now;
            hurtAmount = lastHp - me.Hp;
            hurtByPlayer = logged ? ChatWatch.HurtByPlayer : pvp;
        }
        else if (logged && ChatWatch.HurtAt > hurtAt)
        {
            // Hit and healed between two checks: the log still saw it.
            hurtAt = ChatWatch.HurtAt;
            hurtAmount = 0;
            hurtByPlayer = ChatWatch.HurtByPlayer;
        }
        lastHp = me.Hp;
        lastMaxHp = me.MaxHp;
        return hurtAt == DateTime.MinValue ? (double.MaxValue, 0, false) : ((now - hurtAt).TotalSeconds, hurtAmount, hurtByPlayer);
    }
}
