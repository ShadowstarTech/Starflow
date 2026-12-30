using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Character = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace Starflow;

// Abilities and spells as they take effect. It only reads them, and only listens while a card or an open window wants to know.
internal static unsafe class AbilityWatch
{
    private const byte Ability = 1;
    private const uint AutoAttack = 1;
    private const int MaxLines = 60;
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(2);

    private static Hook<ActionEffectHandler.Delegates.Receive>? hook;
    private static bool on;
    private static bool failed;
    private static readonly List<(DateTime At, AbilityLine Line)> lines = [];
    private static readonly object gate = new();

    public static bool Available => !failed;
    public static int Seen { get; private set; }

    public static void Listen(bool want)
    {
        if (want == on || failed) return;
        try
        {
            if (want)
            {
                hook ??= Plugin.Interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>((nint)ActionEffectHandler.MemberFunctionPointers.Receive, OnReceive);
                hook.Enable();
            }
            else hook?.Disable();
            on = want;
        }
        catch (Exception ex)
        {
            failed = true;
            Plugin.Log.Warning(ex, "Ability watch is off: the game's ability function was not found");
        }
    }

    public static void Stop()
    {
        hook?.Dispose();
        hook = null;
        on = false;
        lock (gate) lines.Clear();
    }

    public static List<AbilityLine> Recent()
    {
        var now = DateTime.UtcNow;
        lock (gate)
        {
            if (lines.Count == 0) return [];
            lines.RemoveAll(l => now - l.At > Keep);
            return lines.ConvertAll(l => l.Line with { AgeSec = (now - l.At).TotalSeconds });
        }
    }

    private static void OnReceive(uint casterId, Character* caster, Vector3* at, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targets)
    {
        try { See(casterId, header, targets); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Ability read failed"); }
        hook!.Original(casterId, caster, at, header, effects, targets);
    }

    private static void See(uint casterId, ActionEffectHandler.Header* header, GameObjectId* targets)
    {
        if (header is null || header->ActionType != Ability || Plugin.ObjectTable.LocalPlayer is not { } me) return;
        var byMe = casterId == me.EntityId;
        // In PvP only your own count.
        if (!byMe && Plugin.ClientState.IsPvP) return;
        var onMe = false;
        uint other = 0;
        for (var i = 0; targets is not null && i < header->NumTargets; i++)
        {
            var id = targets[i].ObjectId;
            if (id == me.EntityId) onMe = true;
            else if (other == 0) other = id;
        }
        var who = byMe ? me : Plugin.ObjectTable.SearchByEntityId(casterId);
        var enemy = who is IBattleNpc { BattleNpcKind: Dalamud.Game.ClientState.Objects.Enums.BattleNpcSubKind.Combatant };
        // Pets, companions, and enemies busy with someone else are left out.
        if (who is null || (who is not IPlayerCharacter && !(enemy && onMe))) return;
        if (GameData.AbilityName(header->ActionId) is not { Length: > 0 } name) return;
        Seen++;
        var target = byMe && other != 0 && Plugin.ObjectTable.SearchByEntityId(other) is IPlayerCharacter player ? player.Name.TextValue : string.Empty;
        lock (gate)
        {
            lines.Add((DateTime.UtcNow, new AbilityLine(name, who.Name.TextValue, target, byMe, onMe, enemy, 0)));
            if (lines.Count > MaxLines) lines.RemoveAt(0);
        }
    }

    // Blank for auto-attacks, which would drown out the rest.
    internal static string NameOf(uint id) =>
        Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault(id) is { } row && row.ActionCategory.RowId != AutoAttack
            ? row.Name.ToString() : string.Empty;
}
