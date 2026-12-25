using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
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

    private static World CaptureCore()
    {
        var player = Plugin.ObjectTable.LocalPlayer;
        var logged = Plugin.ClientState.IsLoggedIn && player is not null;
        var job = player?.ClassJob.ValueNullable;
        var world = player?.CurrentWorld.ValueNullable;
        var home = player?.HomeWorld.ValueNullable;
        uint territoryId = Plugin.ClientState.TerritoryType;
        var territory = Plugin.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(territoryId);
        var intended = territory?.TerritoryIntendedUse.RowId ?? 0;
        // The party list leaves out a cross-world party that is not in a duty.
        var party = Math.Max(Plugin.PartyList.Length, InfoProxyCrossRealm.IsCrossRealmParty() ? InfoProxyCrossRealm.GetPartyMemberCount() : 0);
        var now = DateTime.Now;
        var eorzeaSeconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 144 / 7 / 1000;
        var eorzeaHour = (int)(eorzeaSeconds / 3600 % 24);
        var eorzeaMinute = (int)(eorzeaSeconds / 60 % 60);

        var people = Safe(() => ReadPeople(player), [], "Players around you");
        var close = people.FindAll(p => p.Far <= Starflow.People.RangeUsual);
        var targeters = people.FindAll(p => p.OnMe);
        targeters.Sort((a, b) => a.Far.CompareTo(b.Far));
        var (area, subArea) = ReadArea();
        var accessory = ReadAccessory(player?.Address ?? IntPtr.Zero);

        var places = PlacesOf(intended);
        var states = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string name, bool on)
        {
            if (on) states.Add(name);
        }

        Add("LoggedIn", logged);
        Add("InCombat", Flag(ConditionFlag.InCombat));
        Add("InDuty", Duty());
        Add("DutyReady", Flag(ConditionFlag.WaitingForDuty) || Flag(ConditionFlag.WaitingForDutyFinder));
        Add("InQueue", Flag(ConditionFlag.InDutyQueue));
        // The game sets WatchingCutscene in Group Pose too.
        Add("Cutscene", (Flag(ConditionFlag.WatchingCutscene) && !Plugin.ClientState.IsGPosing) || Flag(ConditionFlag.WatchingCutscene78) || Flag(ConditionFlag.OccupiedInCutSceneEvent));
        Add("Mounted", Flag(ConditionFlag.Mounted) || Flag(ConditionFlag.RidingPillion));
        Add("Flying", Flag(ConditionFlag.InFlight));
        Add("Swimming", Flag(ConditionFlag.Swimming));
        Add("Diving", Flag(ConditionFlag.Diving));
        Add("Crafting", Flag(ConditionFlag.Crafting) || Flag(ConditionFlag.ExecutingCraftingAction) || Flag(ConditionFlag.PreparingToCraft));
        Add("Gathering", Flag(ConditionFlag.Gathering) || Flag(ConditionFlag.ExecutingGatheringAction));
        Add("Dead", Flag(ConditionFlag.Unconscious));
        Add("Occupied", Flag(ConditionFlag.Occupied) || Flag(ConditionFlag.Occupied30) || Flag(ConditionFlag.Occupied33) || Flag(ConditionFlag.Occupied38) || Flag(ConditionFlag.Occupied39));
        Add("BetweenAreas", Flag(ConditionFlag.BetweenAreas) || Flag(ConditionFlag.BetweenAreas51));
        Add("Casting", Flag(ConditionFlag.Casting) || Flag(ConditionFlag.Casting87));
        Add("Fishing", Flag(ConditionFlag.Fishing));
        Add("PvP", Flag(ConditionFlag.PvPDisplayActive) || places.Contains("PvP"));
        Add("Housing", Flag(ConditionFlag.UsingHousingFunctions) || places.Contains("Housing"));
        Add("WeaponDrawn", player?.StatusFlags.HasFlag(StatusFlags.WeaponOut) == true);
        Add("InParty", party > 1);
        Add("PartyLeader", party > 1 && LeadsParty(player));
        Add("Background", GameWatch.InBackground());
        Add("HasTarget", Plugin.TargetManager.Target is not null);
        Add("Emoting", Flag(ConditionFlag.Emoting));
        Add("Accessory", accessory.Length > 0);
        Add("Targeted", targeters.Count > 0);
        Add("Performing", Flag(ConditionFlag.Performing));
        Add("Trade", Flag(ConditionFlag.TradeOpen));
        Add("RolePlaying", Flag(ConditionFlag.RolePlaying));
        Add("Sitting", Flag(ConditionFlag.InThatPosition));
        Add("Talking", Flag(ConditionFlag.OccupiedInEvent) || Flag(ConditionFlag.OccupiedInQuestEvent));
        Add("DeepDungeon", Flag(ConditionFlag.InDeepDungeon) || places.Contains("DeepDungeon"));
        ReadModes(Add);
        var busyPlugins = Bridges.Busy();
        Add("PluginBusy", busyPlugins.Count > 0);
        foreach (var place in places) states.Add(place);

        var worldName = world?.Name.ToString() ?? string.Empty;
        var zoneName = territory?.PlaceName.ValueNullable?.Name.ToString() ?? territoryId.ToString();
        var commends = (int)Plugin.PlayerState.PlayerCommendations;
        if (logged)
        {
            var at = DateTime.UtcNow;
            var key = $"{player!.Name.TextValue}@{home?.Name.ToString()}";
            GameWatch.Moments.At(key, worldName, territoryId, zoneName, states.Contains("BetweenAreas"), at);
            GameWatch.Moments.Commends(commends, at);
            if (GameWatch.Moments.SetAway(states.Contains("Background") || player.OnlineStatus.RowId is BusyStatus or AwayStatus)) Plugin.Instance.CameBack();
            GameWatch.Friends();
        }

        var (weatherId, weather) = ReadWeather();
        var (before, next, nextMinutes) = ReadForecast(territory);
        var inDuty = states.Contains("InDuty");
        var role = RoleOf(job?.Abbreviation.ToString() ?? string.Empty, job?.Role ?? 0);
        var target = Plugin.TargetManager.Target;
        var me = UnitOf(player);
        var hurt = TrackHurt(me, states.Contains("PvP"));
        var mates = PartyUnits(player?.EntityId ?? 0);
        if (logged && !states.Contains("BetweenAreas")) Watch.See(Pulses(me, people, territoryId, states.Contains("PvP")), DateTime.UtcNow);

        return new World
        {
            Now = now,
            LoggedIn = logged,
            TerritoryId = territoryId,
            TerritoryName = zoneName,
            RegionName = territory?.PlaceNameRegion.ValueNullable?.Name.ToString() ?? string.Empty,
            WorldName = worldName,
            DataCenterName = world?.DataCenter.ValueNullable?.Name.ToString() ?? string.Empty,
            HomeWorldName = home?.Name.ToString() ?? string.Empty,
            JobAbbr = job?.Abbreviation.ToString() ?? string.Empty,
            JobName = Title(job?.Name.ToString() ?? string.Empty),
            CharacterName = player?.Name.TextValue ?? string.Empty,
            DutyName = inDuty ? territory?.ContentFinderCondition.ValueNullable?.Name.ToString() ?? string.Empty : string.Empty,
            DutyId = inDuty ? territory?.ContentFinderCondition.RowId ?? 0 : 0,
            Role = role,
            RoleType = Catalog.RoleType(role, job?.Role ?? 0, job?.PrimaryStat ?? 0),
            Level = player?.Level ?? 0,
            PartySize = party <= 0 ? (logged ? 1 : 0) : party,
            Companions = CountCompanions(),
            Alliance = Plugin.PartyList.IsAlliance,
            Nearby = close.Count,
            NearbyNames = close.ConvertAll(p => p.Name),
            People = people,
            At = player?.Position ?? default,
            TargetAt = target?.Position,
            Area = area,
            SubArea = subArea,
            Minion = Safe(() => OwnedThing.Minions.Name(OwnedThing.Minions.Out()), string.Empty, "Your minion"),
            ThingSource = ReadThings,
            FishingSource = ReadFishing,
            Worlds = ChatWatch.HomeWorlds,
            LocalHour = now.Hour,
            LocalMinute = now.Minute,
            EorzeaHour = eorzeaHour,
            EorzeaMinute = eorzeaMinute,
            WeatherId = weatherId,
            Weather = weather,
            WeatherBefore = before,
            WeatherNext = next,
            WeatherNextMinutes = nextMinutes,
            Mount = ReadMount(player?.Address ?? IntPtr.Zero),
            Accessory = accessory,
            Targeters = targeters.ConvertAll(t => t.Name),
            Housing = HousingReader.Read(territoryId),
            OnlineStatus = player?.OnlineStatus.ValueNullable?.Name.ToString() ?? string.Empty,
            Target = TargetOf(),
            TargetName = target?.Name.TextValue ?? string.Empty,
            TargetJob = (target as Dalamud.Game.ClientState.Objects.Types.ICharacter)?.ClassJob.ValueNullable?.Abbreviation.ToString() ?? string.Empty,
            States = states,
            Places = places,
            Me = me,
            TargetUnit = UnitOf(target as Dalamud.Game.ClientState.Objects.Types.ICharacter),
            Party = mates,
            Health = Watch.Recent(DateTime.UtcNow),
            EnemiesOnMe = EnemiesOn(player),
            HurtAgoSec = hurt.Ago,
            HurtAmount = hurt.Amount,
            HurtByPlayer = hurt.ByPlayer,
            Chat = ChatWatch.Recent(),
            Emotes = EmoteWatch.Recent(),
            BusyPlugins = busyPlugins,
            Happened = GameWatch.Moments.Recent(DateTime.UtcNow),
            MissedTells = GameWatch.Moments.MissedTells,
            MissedFrom = [.. GameWatch.Moments.MissedFrom],
            Commends = commends,
            SearchComment = logged ? ReadSearchComment() : string.Empty,
            WindowSource = logged ? () => Safe(ReadWindows, GameWindows.None, "The open windows") : null,
            PartyFinderComment = logged ? ReadPartyFinderComment() : string.Empty,
            Saved = Plugin.Instance.Configuration.Saved,
            MoodleSource = logged ? Bridges.MyMoodles : null,
        };
    }

    private static unsafe string ReadSearchComment()
    {
        var detail = InfoProxyDetail.Instance();
        return detail is null ? string.Empty : detail->SearchComment.ToString();
    }

    private static unsafe string ReadPartyFinderComment()
    {
        var finder = AgentLookingForGroup.Instance();
        return finder is null ? string.Empty : finder->StoredRecruitmentInfo.CommentString;
    }

    // Rows in the game's OnlineStatus sheet.
    private const uint BusyStatus = 12;
    private const uint AwayStatus = 17;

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
    private static (string Before, string Next, int NextMinutes) ReadForecast(TerritoryType? territory)
    {
        try
        {
            if (territory is null) return (string.Empty, string.Empty, 0);
            var rate = territory.Value.WeatherRate.ValueNullable;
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
            return (At(start - Forecast.WindowSeconds), At(start + Forecast.WindowSeconds), minutes);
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

    private static Unit UnitOf(Dalamud.Game.ClientState.Objects.Types.ICharacter? c)
    {
        if (c is null) return Unit.None;
        try
        {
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
                Effects = c is Dalamud.Game.ClientState.Objects.Types.IBattleChara b ? EffectNames(b.StatusList) : [],
            };
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Unit read failed");
            return Unit.None;
        }
    }

    private static List<string> EffectNames(Dalamud.Game.ClientState.Statuses.StatusList? list)
    {
        var names = new List<string>();
        if (list is null) return names;
        foreach (var status in list)
        {
            if (status is null || status.StatusId == 0) continue;
            var name = status.GameData.ValueNullable?.Name.ToString() ?? string.Empty;
            if (name.Length > 0) names.Add(name);
        }
        return names;
    }

    private static List<Unit> PartyUnits(uint self)
    {
        var list = new List<Unit>();
        try
        {
            foreach (var member in Plugin.PartyList)
            {
                if (member is null || member.EntityId == self) continue;
                list.Add(new Unit
                {
                    Name = member.Name.TextValue,
                    Hp = (int)member.CurrentHP,
                    MaxHp = (int)member.MaxHP,
                    Mp = (int)member.CurrentMP,
                    MaxMp = (int)member.MaxMP,
                    Effects = EffectNames(member.Statuses),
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
