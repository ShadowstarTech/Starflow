using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Housing;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

namespace Starflow;

// The modes in StateTable: Group Pose, building, the camera, typing, and the game's smaller ones.
public sealed partial class World
{
    private static void ReadModes(Action<string, bool> add)
    {
        add("GPose", Plugin.ClientState.IsGPosing);
        add("BuildMode", Flag(ConditionFlag.UsingHousingFunctions) || Safe(PlacingFurniture, false, "Build mode"));
        add("IdleCamera", Safe(() => GameMain.IsInIdleCam(), false, "The idle camera"));
        add("FirstPerson", Safe(InFirstPerson, false, "The camera"));
        add("HudHidden", Plugin.GameGui.GameUiHidden);
        add("Typing", Safe(IsTyping, false, "The text cursor"));
        add("Walking", Safe(IsWalkMode, false, "Walk mode"));
        add("AutoRun", Safe(() => InputManager.IsAutoRunning(), false, "Auto-run"));

        add("EditingPortrait", Flag(ConditionFlag.EditingPortrait));
        add("StrategyBoard", Flag(ConditionFlag.EditingStrategyBoard));
        add("DutyRecorder", Flag(ConditionFlag.DutyRecorderPlayback));
        add("PartyFinder", Flag(ConditionFlag.RecruitingWorldOnly) || Safe(IsRecruiting, false, "The Party Finder listing"));
        add("Melding", Flag(ConditionFlag.MeldingMateria));
        add("Carrying", Flag(ConditionFlag.CarryingObject) || Flag(ConditionFlag.CarryingItem));
        add("SummoningBell", Flag(ConditionFlag.OccupiedSummoningBell));
        add("Passenger", Flag(ConditionFlag.RidingPillion));
        add("Jumping", Flag(ConditionFlag.Jumping) || Flag(ConditionFlag.Jumping61));
        add("WorldVisit", Flag(ConditionFlag.ReadyingVisitOtherWorld) || Flag(ConditionFlag.WaitingToVisitOtherWorld));
        add("Stealthed", Flag(ConditionFlag.Stealthed));
        add("Transformed", Flag(ConditionFlag.Transformed));
        add("Disguised", Flag(ConditionFlag.Disguised));
        add("DuelingArea", Flag(ConditionFlag.InDuelingArea));
        add("ChocoboRacing", Flag(ConditionFlag.ChocoboRacing));
        add("Verminion", Flag(ConditionFlag.PlayingLordOfVerminion));
        add("MiniGame", Flag(ConditionFlag.PlayingMiniGame));
    }

    // Row in the game's OnlineStatus sheet: Recruiting Party Members.
    private const byte RecruitingStatus = 26;

    // UsingPartyFinder won't do: the game sets it for browsing the Party Finder too. The status is looked up in the list of
    // all you have, because Away or Busy can be the one that shows.
    private static unsafe bool IsRecruiting()
    {
        var info = InfoModule.Instance();
        return (info != null && info->IsOnlineStatusSet(RecruitingStatus)) || Plugin.ObjectTable.LocalPlayer?.OnlineStatus.RowId == RecruitingStatus;
    }

    private static unsafe GameWindows ReadWindows()
    {
        var manager = RaptureAtkUnitManager.Instance();
        if (manager == null) return GameWindows.None;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var titled = new List<string>();
        ref var list = ref manager->AtkUnitManager.AllLoadedUnitsList;
        for (var i = 0; i < Math.Min((int)list.Count, list.Entries.Length); i++)
        {
            var window = list.Entries[i].Value;
            if (window == null || !window->IsReady || !window->IsVisible) continue;
            var name = window->NameString;
            if (name.Length == 0 || !names.Add(name)) continue;
            // A part of another window, such as a tab, has a host.
            if (window->WindowNode != null && window->HostId == 0 && name[0] != '_') titled.Add(name);
        }
        return new GameWindows(names, titled);
    }

    private static unsafe bool PlacingFurniture()
    {
        var world = LayoutWorld.Instance();
        return world != null && world->HousingLayoutController != null && world->HousingLayoutController->LayoutMode != LayoutMode.None;
    }

    private static unsafe bool InFirstPerson()
    {
        var cameras = CameraManager.Instance();
        return cameras != null && cameras->Camera != null && cameras->Camera->ZoomMode == CameraZoomMode.FirstPerson;
    }

    private static unsafe bool IsTyping()
    {
        var module = RaptureAtkModule.Instance();
        return module != null && module->AtkModule.IsTextInputActive();
    }

    private static unsafe bool IsWalkMode()
    {
        var control = Control.Instance();
        return control != null && control->IsWalking;
    }
}
