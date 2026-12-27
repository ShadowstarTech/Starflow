using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using ContentRoulette = Lumina.Excel.Sheets.ContentRoulette;
using InstanceContent = FFXIVClientStructs.FFXIV.Client.Game.UI.InstanceContent;

namespace Starflow;

// Reads the counters behind the Dailies and Retainers card, one at a time and only when a card asks.
internal static unsafe class DailyReader
{
    public static int? Read(string key, string picks) => key switch
    {
        Dailies.Retainers => Retainers(),
        Dailies.Roulettes => Roulettes(picks),
        "allied" => QuestManager.Instance() is var quests && quests is not null ? (int)quests->GetBeastTribeAllowance() : null,
        "leves" => QuestManager.Instance() is var leves && leves is not null ? leves->NumLeveAllowances : null,
        "deliveries" => SatisfactionSupplyManager.Instance() is var supply && supply is not null ? supply->GetRemainingAllowances() : null,
        "tomes" => Tomes(),
        "tails" => PlayerState.Instance() is var player && player is not null && player->HasWeeklyBingoJournal && !player->IsWeeklyBingoExpired() ? player->WeeklyBingoNumPlacedStickers : null,
        "map" => Map(),
        "seals" => Seals(),
        "mgp" => InventoryManager.Instance() is var bags && bags is not null ? (int)bags->GetGoldSaucerCoin() : null,
        _ => null,
    };

    private static int? Tomes()
    {
        var bags = InventoryManager.Instance();
        var limit = InventoryManager.GetLimitedTomestoneWeeklyLimit();
        return bags is null || limit <= 0 ? null : Math.Max(0, limit - bags->GetWeeklyAcquiredTomestoneCount());
    }

    private static int? Map()
    {
        var state = UIState.Instance();
        if (state is null || state->GetNextMapAllowanceTimestamp() is not (> 0 and var at)) return null;
        return at <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? 1 : 0;
    }

    private static int? Seals()
    {
        var player = PlayerState.Instance();
        var bags = InventoryManager.Instance();
        if (player is null || bags is null || player->GrandCompany == 0) return null;
        return (int)bags->GetMaxCompanySeals(player->GrandCompany) - (int)bags->GetCompanySeals(player->GrandCompany);
    }

    private static int? Roulettes(string picks)
    {
        var content = InstanceContent.Instance();
        if (content is null) return null;
        return ValueList.Parts(picks).Count(p => byte.TryParse(p.TrimStart('='), out var id) && id > 0 && !content->IsRouletteComplete(id));
    }

    // The game forgets the times when you log out, so Starflow keeps the last ones it saw for each character.
    private static int? Retainers()
    {
        var cfg = Plugin.Instance.Configuration;
        var key = Plugin.Instance.Engine.Last.CharacterKey;
        var manager = RetainerManager.Instance();
        if (manager is not null && manager->IsReady && key.Length > 0)
        {
            var ends = new List<uint>();
            foreach (ref var retainer in manager->Retainers)
                if (retainer.RetainerId != 0 && retainer.Available) ends.Add(retainer.VentureId == 0 ? 0 : retainer.VentureComplete);
            if (ends.Count > 0 && (!cfg.Ventures.TryGetValue(key, out var had) || !had.SequenceEqual(ends)))
            {
                cfg.Ventures[key] = ends;
                cfg.Save();
            }
        }
        return cfg.Ventures.TryGetValue(key, out var known) ? Dailies.Back(known, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) : null;
    }

    private static List<ListItem>? roulettes;

    public static IReadOnlyList<ListItem> RouletteRows() => roulettes ??= [.. Plugin.DataManager.GetExcelSheet<ContentRoulette>()
        .Where(r => r.RowId is > 0 and < 256 && r.IsInDutyFinder && r.Name.ToString().Length > 0)
        .OrderBy(r => r.SortKey)
        .Select(r => new ListItem(r.RowId.ToString(System.Globalization.CultureInfo.InvariantCulture), Short(r.Name.ToString()), string.Empty))];

    public static string RouletteName(string part) => RouletteRows().FirstOrDefault(r => r.Key == part.TrimStart('=')) is { Label.Length: > 0 } row ? row.Label : part;

    private static string Short(string name) => name.Contains(": ", StringComparison.Ordinal) ? name[(name.IndexOf(": ", StringComparison.Ordinal) + 2)..] : name;
}
