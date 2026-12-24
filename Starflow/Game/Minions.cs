using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using MinionRow = Lumina.Excel.Sheets.Companion;

namespace Starflow;

// Your minions: which are yours, which one is out, and swapping them. Summoning works like a switch in the game, the
// same minion again sends it away, so what is out is always looked at first.
internal static class Minions
{
    private static List<(uint Id, string Name)>? all;

    private static List<(uint Id, string Name)> All() => all ??= Plugin.DataManager.GetExcelSheet<MinionRow>()
        .Select(r => (r.RowId, Name: CultureInfo.InvariantCulture.TextInfo.ToTitleCase(r.Singular.ToString())))
        .Where(r => r.RowId > 0 && r.Name.Length > 0).ToList();

    public static unsafe List<(uint Id, string Name)> Owned()
    {
        var ui = UIState.Instance();
        return ui is null ? [] : All().FindAll(m => ui->IsCompanionUnlocked(m.Id));
    }

    public static IReadOnlyList<string> OwnedNames() => Owned().Select(m => m.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    public static string Name(uint id) => id == 0 ? string.Empty : All().Find(m => m.Id == id).Name ?? $"#{id}";

    // The minion you have out, or 0.
    public static unsafe uint Out()
    {
        if (Me() is var me && me is null) return 0;
        var minion = me->CompanionData.CompanionObject;
        return minion is not null ? minion->BaseId : me->CompanionData.CompanionId;
    }

    // Its place in the object list, so yours is not something you are near.
    public static unsafe ulong MineId()
    {
        if (Me() is var me && me is null) return 0;
        var minion = me->CompanionData.CompanionObject;
        return minion is null ? 0 : (ulong)minion->GetGameObjectId();
    }

    private static unsafe GameCharacter* Me() => (GameCharacter*)(Plugin.ObjectTable.LocalPlayer?.Address ?? IntPtr.Zero);

    // was: the one that was out before, for putting it back.
    public static bool Run(Card card, out string detail, out string was)
    {
        var now = Out();
        was = now.ToString(CultureInfo.InvariantCulture);
        if (card.Option == "dismiss")
        {
            detail = now == 0 ? "No minion was out" : $"Sent {Name(now)} away";
            return now == 0 || Use(now, ref detail);
        }

        var owned = Owned();
        var words = (card.Value ?? string.Empty).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var pool = words.Length == 0 ? owned : words.SelectMany(word => Named(owned, word)).DistinctBy(m => m.Id).ToList();
        if (pool.Count == 0)
        {
            detail = words.Length == 0 ? "You have no minions yet." : $"You have no minion called {card.Value!.Trim()}.";
            return false;
        }
        if (card.Option == "summon") pool = [pool[0]];
        else if (pool.Count > 1) pool.RemoveAll(m => m.Id == now);
        var pick = pool[Random.Shared.Next(pool.Count)];
        detail = pick.Id == now ? $"{pick.Name} was already out" : $"Summoned {pick.Name}";
        return pick.Id == now || Use(pick.Id, ref detail);
    }

    public static bool PutBack(string original, out string error)
    {
        error = string.Empty;
        var now = Out();
        if (!uint.TryParse(original, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == now) return true;
        return Use(id == 0 ? now : id, ref error);
    }

    private static List<(uint Id, string Name)> Named(List<(uint Id, string Name)> owned, string word) =>
        owned.FindAll(m => m.Name.Equals(word, StringComparison.OrdinalIgnoreCase)) is { Count: > 0 } exact ? exact
            : owned.FindAll(m => m.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static unsafe bool Use(uint id, ref string detail)
    {
        var actions = ActionManager.Instance();
        if (actions is not null && actions->GetActionStatus(ActionType.Companion, id) == 0 && actions->UseAction(ActionType.Companion, id)) return true;
        detail = "The game does not allow minions here or right now.";
        return false;
    }
}
