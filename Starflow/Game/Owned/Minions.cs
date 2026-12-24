using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;

namespace Starflow;

internal sealed class Minions : OwnedThing
{
    public override string CardType => Starflow.CardType.Minion;
    public override string Slot => "minion";
    public override string What => "minion";
    protected override ActionType Kind => ActionType.Companion;
    protected override bool SwapsAtOnce => true;
    // It wanders off on its own, such as when you mount or zone, so what is out says nothing about what you want.
    protected override bool OnlyUntouched => false;

    protected override IEnumerable<(uint, string)> Read() => Plugin.DataManager.GetExcelSheet<Companion>().Select(r => (r.RowId, Title(r.Singular.ToString())));

    protected override unsafe bool Have(uint id) => UIState.Instance() is var ui && ui is not null && ui->IsCompanionUnlocked(id);

    public override unsafe uint Out()
    {
        if (Me() is var me && me is null) return 0;
        var minion = me->CompanionData.CompanionObject;
        return minion is not null ? minion->BaseId : me->CompanionData.CompanionId;
    }

    // Its place in the object list, so yours is not something you are near.
    public unsafe ulong MineId()
    {
        if (Me() is var me && me is null) return 0;
        var minion = me->CompanionData.CompanionObject;
        return minion is null ? 0 : (ulong)minion->GetGameObjectId();
    }
}
