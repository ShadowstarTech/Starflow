using System;
using System.Collections.Generic;
using System.Globalization;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace Starflow;

// Your gear sets and HUD layouts, read from the game and changed with its own commands. Also walking, which has none.
internal static unsafe class Wardrobe
{
    private static List<GearSets.GearSet> sets = [];
    private static long setsAt;

    public static IReadOnlyList<GearSets.GearSet> Sets()
    {
        var now = Environment.TickCount64;
        if (setsAt != 0 && now - setsAt < 1500) return sets;
        setsAt = now;
        var found = new List<GearSets.GearSet>();
        var module = RaptureGearsetModule.Instance();
        if (module is null || !Plugin.ClientState.IsLoggedIn) return sets = found;
        for (var i = 0; i < 100; i++)
        {
            if (!module->IsValidGearset(i)) continue;
            var set = module->GetGearset(i);
            if (set is null || !set->Flags.HasFlag(RaptureGearsetModule.GearsetFlag.Exists)) continue;
            var job = Plugin.DataManager.GetExcelSheet<ClassJob>().GetRowOrDefault(set->ClassJob)?.Abbreviation.ToString() ?? string.Empty;
            found.Add(new(i + 1, set->NameString, job, set->ItemLevel));
        }
        return sets = found;
    }

    // The set you put on last, or null.
    public static GearSets.GearSet? Worn()
    {
        var module = RaptureGearsetModule.Instance();
        if (module is null) return null;
        var now = module->CurrentGearsetIndex + 1;
        return ((List<GearSets.GearSet>)Sets()).Find(s => s.Number == now);
    }

    public static ActResult Wear(string value)
    {
        if (GearSets.Find(value, Sets()) is not { } set) return new ActResult(false, $"You have no gear set {value.Trim()}. Pick it again on the card.");
        var before = Worn();
        if (before == set) return new ActResult(true, $"{set.Name} was already on", GearSets.Slot, set.Key);
        if (Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]) return new ActResult(false, "You're in combat, so your gear can't change.");
        if (!ChatSender.TrySend($"/gearset change {set.Number}", out var error)) return new ActResult(false, error);
        return new ActResult(true, set.Key, GearSets.Slot, before?.Key ?? string.Empty, Look: () => StillWearing(set.Number), Set: set.Key);
    }

    // The game can say no, such as when a job can't change in a duty.
    public static string? StillWearing(int wanted) => Worn() is { } on && on.Number != wanted ? $"The game kept you on {on.Name}." : null;

    // The layout in use, 1 to 4, or 0 when it can't be read.
    public static int Layout()
    {
        var config = AddonConfig.Instance();
        if (config is null || !config->IsLoaded || config->ActiveDataSet is null) return 0;
        var now = config->ActiveDataSet->CurrentHudLayout;
        return now is >= 0 and < HudLayouts.Most ? now + 1 : 0;
    }

    public static ActResult ShowLayout(int wanted)
    {
        var before = Layout();
        var old = before == 0 ? string.Empty : before.ToString(CultureInfo.InvariantCulture);
        if (before == wanted) return new ActResult(true, $"HUD layout {wanted} was already on", HudLayouts.Slot, old);
        if (!ChatSender.TrySend($"/hudlayout {wanted}", out var error)) return new ActResult(false, error);
        return new ActResult(true, $"HUD layout {wanted}", HudLayouts.Slot, old, Look: () => StillShowing(wanted), Set: wanted.ToString(CultureInfo.InvariantCulture));
    }

    public static string? StillShowing(int wanted) => Layout() is var now && now != 0 && now != wanted ? $"The game kept HUD layout {now}." : null;

    // On while you walk, or null when it can't be read.
    public static string? Walking() => Control.Instance() is var control && control is null ? null : control->IsWalking ? "on" : "off";

    public static ActResult Walk(bool walk)
    {
        if (Walking() is not { } was) return new ActResult(false, "The game isn't ready for that yet.");
        Control.Instance()->IsWalking = walk;
        return new ActResult(true, walk ? "Walking" : "Running", CardType.Walk, was, Set: walk ? "on" : "off");
    }

    public static bool PutBack(string key, string original, out string error)
    {
        if (key == CardType.Walk)
        {
            var back = Walk(original == "on");
            error = back.Ok ? string.Empty : back.Detail;
            return back.Ok;
        }
        error = "What you had before could not be read.";
        if (original.Length == 0) return false;
        var result = key == GearSets.Slot ? Wear(original) : ShowLayout(int.TryParse(original, out var n) ? Math.Clamp(n, 1, HudLayouts.Most) : 1);
        error = result.Ok ? string.Empty : result.Detail;
        return result.Ok;
    }
}
