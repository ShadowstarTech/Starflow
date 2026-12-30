using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace Starflow;

// Reads who and what is around you.
public sealed partial class World
{
    private const uint RolePlayStatus = 22;

    private static uint fishingZone;
    private static List<(string Name, Vector2 At, float Radius)> fishing = [];

    // A reader that fails is only blank. The rest of the snapshot still counts.
    private static T Safe<T>(Func<T> read, T blank, string what)
    {
        try
        {
            return read();
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "{What} could not be read", what);
            return blank;
        }
    }

    private static List<Person> ReadPeople(IPlayerCharacter? me)
    {
        var list = new List<Person>();
        if (me is null) return list;
        var targeted = Plugin.TargetManager.Target?.EntityId;
        // Slower to read, so only for a card that asks. In PvP nobody gets told what the other side is up to.
        var closer = !Plugin.ClientState.IsPvP && Starflow.People.AnyAsks(Plugin.Instance.Configuration.Flows);
        var players = closer ? PlayersById() : [];
        var regulars = Plugin.Instance.Configuration.Venue.Regulars;
        foreach (var obj in Plugin.ObjectTable)
        {
            // From 200 on are copies the game makes for itself, such as the ones that pose in Group Pose.
            if (obj.ObjectIndex >= 200 || obj is not IPlayerCharacter pc || pc.EntityId == me.EntityId) continue;
            var name = pc.Name.TextValue;
            if (name.Length == 0) continue;
            var mode = ModeOf(pc.Address);
            list.Add(new Person(name, pc.HomeWorld.ValueNullable?.Name.ToString() ?? string.Empty, pc.EntityId, pc.Position, Vector3.Distance(pc.Position, me.Position))
            {
                Music = mode == CharacterModes.Performance,
                Looping = mode == CharacterModes.EmoteLoop,
                Sitting = mode == CharacterModes.InPositionLoop,
                Fighting = pc.StatusFlags.HasFlag(StatusFlags.InCombat),
                OnMe = pc.TargetObjectId == me.GameObjectId,
                IsTarget = pc.EntityId == targeted,
                Friend = pc.StatusFlags.HasFlag(StatusFlags.Friend),
                Party = pc.StatusFlags.HasFlag(StatusFlags.PartyMember) || pc.StatusFlags.HasFlag(StatusFlags.AllianceMember),
                Regular = regulars.Count > 0 && Regulars.Find(regulars, name + "@" + (pc.HomeWorld.ValueNullable?.Name.ToString() ?? string.Empty)) is not null,
                Away = pc.OnlineStatus.RowId == AwayStatus,
                RolePlaying = pc.OnlineStatus.RowId == RolePlayStatus,
                Hp = (int)pc.CurrentHp,
                MaxHp = (int)pc.MaxHp,
                Effects = closer ? EffectsOf(pc.StatusList).Names : null,
                Targets = players.GetValueOrDefault(pc.TargetObjectId, string.Empty),
            });
        }
        return list;
    }

    private static Dictionary<ulong, string> PlayersById()
    {
        var all = new Dictionary<ulong, string>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj.ObjectIndex >= 200 || obj is not IPlayerCharacter pc) continue;
            var home = pc.HomeWorld.ValueNullable?.Name.ToString() ?? string.Empty;
            all[pc.GameObjectId] = home.Length == 0 ? pc.Name.TextValue : $"{pc.Name.TextValue}@{home}";
        }
        return all;
    }

    private static unsafe CharacterModes ModeOf(IntPtr address) => address == IntPtr.Zero ? CharacterModes.None : ((GameCharacter*)address)->Mode;

    // Everything with a name except players, enemies, mounts, and retainers.
    private static IReadOnlyList<Thing> ReadThings()
    {
        var list = new List<Thing>();
        try
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } me) return list;
            var mine = OwnedThing.Minions.MineId();
            foreach (var obj in Plugin.ObjectTable)
            {
                var kind = obj.ObjectKind switch
                {
                    ObjectKind.EventNpc => "npc",
                    ObjectKind.Aetheryte => "aetheryte",
                    ObjectKind.EventObj or ObjectKind.ReactionEventObject => "object",
                    ObjectKind.HousingEventObject => "furniture",
                    ObjectKind.GatheringPoint => "gathering",
                    ObjectKind.Treasure => "treasure",
                    ObjectKind.Companion => "minion",
                    _ => null,
                };
                if (kind is null || (kind == "minion" && obj.GameObjectId == mine)) continue;
                var name = obj.Name.TextValue;
                if (name.Length > 0) list.Add(new Thing(Title(name), kind, Vector3.Distance(obj.Position, me.Position)));
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Things around you could not be read");
        }
        try { ReadFurniture(list); }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Furniture could not be read");
        }
        return list;
    }

    // Furnishings and garden beds that are placed around you. The game keeps them apart from everything else, without their names.
    private static unsafe void ReadFurniture(List<Thing> list)
    {
        var houses = HousingManager.Instance();
        if (houses is null || Plugin.ObjectTable.LocalPlayer is not { } me) return;
        var now = (void*)houses->CurrentTerritory;
        if (now is null) return;
        var indoors = now == houses->IndoorTerritory;
        if (!indoors && now != houses->OutdoorTerritory) return;
        ref var placed = ref (indoors ? ref houses->IndoorTerritory->FurnitureManager : ref houses->OutdoorTerritory->FurnitureManager).ObjectManager.ObjectArray;
        foreach (var slot in placed.Objects)
        {
            var thing = slot.Value;
            if (thing is null || GameData.FurnitureName(thing->BaseId, indoors) is not { Length: > 0 } name) continue;
            var at = new Vector3(thing->Position.X, thing->Position.Y, thing->Position.Z);
            list.Add(new Thing(Title(name), "furniture", Vector3.Distance(at, me.Position)));
        }
    }

    private static IReadOnlyList<FishingHole> ReadFishing()
    {
        try
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } me) return [];
            uint zone = Plugin.ClientState.TerritoryType;
            if (zone != fishingZone)
            {
                fishing = FishingIn(zone);
                fishingZone = zone;
            }
            var here = new Vector2(me.Position.X, me.Position.Z);
            var list = new List<FishingHole>();
            foreach (var (name, at, radius) in fishing) list.Add(new FishingHole(name, Math.Max(0, Vector2.Distance(here, at) - radius), radius));
            list.Sort((a, b) => a.Radius.CompareTo(b.Radius));
            return list;
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Fishing holes could not be read");
            return [];
        }
    }

    private static List<(string, Vector2, float)> FishingIn(uint zone)
    {
        var list = new List<(string, Vector2, float)>();
        foreach (var row in Plugin.DataManager.GetExcelSheet<FishingSpot>())
        {
            if (row.TerritoryType.RowId != zone || (row.X == 0 && row.Z == 0) || row.TerritoryType.ValueNullable?.Map.ValueNullable is not { } map) continue;
            var name = row.PlaceName.ValueNullable?.Name.ToString() ?? string.Empty;
            // The sheet's radius is in sevenths of a yalm.
            if (name.Length > 0) list.Add((name, Spots.OnMap(row.X, row.Z, map.SizeFactor, map.OffsetX, map.OffsetY), row.Radius / 7f));
        }
        return list;
    }

    private static unsafe (string Area, string SubArea) ReadArea()
    {
        try
        {
            var info = TerritoryInfo.Instance();
            return info is null ? (string.Empty, string.Empty) : (PlaceText(info->AreaPlaceNameId), PlaceText(info->SubAreaPlaceNameId));
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Area read failed");
            return (string.Empty, string.Empty);
        }
    }

    private static string PlaceText(uint id) => id == 0 ? string.Empty : Plugin.DataManager.GetExcelSheet<PlaceName>().GetRowOrDefault(id)?.Name.ToString() ?? string.Empty;
}
