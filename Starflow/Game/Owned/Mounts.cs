using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace Starflow;

internal sealed class Mounts : OwnedThing
{
    // General action: Dismount.
    private const uint Dismount = 23;

    public override string CardType => Starflow.CardType.MountUse;
    public override string Slot => "mount";
    public override string What => "mount";
    protected override ActionType Kind => ActionType.Mount;

    protected override IEnumerable<(uint, string)> Read() => Plugin.DataManager.GetExcelSheet<Mount>().Select(r => (r.RowId, Title(r.Singular.ToString())));

    protected override bool Have(uint id) => Plugin.DataManager.GetExcelSheet<Mount>().GetRowOrDefault(id) is { } row && Plugin.Unlocks.IsMountUnlocked(row);

    public override unsafe uint Out()
    {
        if (!Plugin.Condition[ConditionFlag.Mounted] || (Me() is var me && me is null)) return 0;
        return Me()->Mount.MountId;
    }

    protected override bool PutAway(uint now, int attempt) => Use(ActionType.GeneralAction, Dismount);

    protected override string? Stays() =>
        Plugin.Condition[ConditionFlag.InFlight] || Plugin.Condition[ConditionFlag.Diving] ? "You're flying or diving, so your mount stays." : null;
}
