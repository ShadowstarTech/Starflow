using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace Starflow;

// Parasols, wings, and the other fashion accessories.
internal sealed class Accessories : OwnedThing
{
    // General action: Put Away. The second try, for when using the same one again does not do it.
    private const uint Stow = 28;

    public override string CardType => Starflow.CardType.AccessoryUse;
    public override string Slot => "accessory";
    public override string What => "fashion accessory";
    protected override ActionType Kind => ActionType.Ornament;
    protected override int AwayTries => 2;

    protected override IEnumerable<(uint, string)> Read() => Plugin.DataManager.GetExcelSheet<Ornament>().Select(r => (r.RowId, Title(r.Singular.ToString())));

    protected override bool Have(uint id) => Plugin.DataManager.GetExcelSheet<Ornament>().GetRowOrDefault(id) is { } row && Plugin.Unlocks.IsOrnamentUnlocked(row);

    public override unsafe uint Out() => Me() is var me && me is null ? 0u : me->OrnamentData.OrnamentId;

    protected override bool PutAway(uint now, int attempt) => attempt <= 1 ? Use(Kind, now) : Use(ActionType.GeneralAction, Stow);
}
