using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// The game windows on screen right now. Names is everything visible, by the game's own name. Titled is the ones with a
// title bar, which leaves out the HUD.
public sealed record GameWindows(HashSet<string> Names, IReadOnlyList<string> Titled)
{
    public static readonly GameWindows None = new([], []);
}

// One window as a player knows it. The game can have several names for it, such as the three inventory layouts.
public sealed record WindowInfo(string Label, string Group, string Find, params string[] Names);

// The windows a Game Window card lists. To add one, add its row here: the Open Now list on the card shows the game's name
// for any window that has no row yet.
public static class WindowTable
{
    public const string Any = "Any Window";

    public static readonly string[] Groups = ["Bags and Gear", "People", "Party and Duties", "Shops and Retainers", "Crafting and Gathering", "World and Quests", "Collections", "Settings"];

    public static readonly IReadOnlyList<WindowInfo> All =
    [
        new("Inventory", Groups[0], "bag items", "Inventory", "InventoryLarge", "InventoryExpansion"),
        new("Armoury Chest", Groups[0], "gear armory", "ArmouryBoard"),
        new("Chocobo Saddlebag", Groups[0], "bag", "InventoryBuddy"),
        new("Character", Groups[0], "gear attributes profile", "Character"),
        new("Gear Sets", Groups[0], "gearset", "GearSetList"),
        new("Glamour Dresser", Groups[0], "prism box", "MiragePrismPrismBox"),
        new("Glamour Plates", Groups[0], "outfit", "MiragePrismMiragePlate"),
        new("Armoire", Groups[0], "cabinet", "Cabinet", "CabinetWithdraw"),
        new("Dye", Groups[0], "color", "ColorantColoring"),
        new("Fitting Room", Groups[0], "try on", "Tryon"),
        new("Repair", Groups[0], "mend", "Repair"),
        new("Currency", Groups[0], "gil tomestones money", "Currency"),

        new("Social", Groups[1], "friends party list", "Social"),
        new("Friend List", Groups[1], "friends", "FriendList"),
        new("Free Company", Groups[1], "fc", "FreeCompany"),
        new("Linkshells", Groups[1], "ls cwls", "LinkShell", "CrossWorldLinkshell"),
        new("Player Search", Groups[1], "results", "SocialList"),
        new("Blacklist", Groups[1], "block", "BlackList"),
        new("Examine", Groups[1], "inspect", "CharacterInspect"),
        new("Adventurer Plate", Groups[1], "portrait card", "CharaCard"),
        new("Mail", Groups[1], "moogle letters", "LetterList", "LetterViewer", "LetterEditor"),
        new("Trade", Groups[1], "gil items", "Trade"),

        new("Party Finder", Groups[2], "pf listings recruit", "LookingForGroup"),
        new("Party Finder Listing", Groups[2], "pf details join", "LookingForGroupDetail"),
        new("Party Finder Setup", Groups[2], "pf recruitment criteria post", "LookingForGroupCondition"),
        new("Duty Finder", Groups[2], "queue roulette", "ContentsFinder"),
        new("Duty Ready", Groups[2], "commence pop queue", "ContentsFinderConfirm"),
        new("Raid Finder", Groups[2], "queue", "RaidFinder"),
        new("Commendation Vote", Groups[2], "mvp player", "VoteMvp"),
        new("Loot Rolls", Groups[2], "need greed", "NeedGreed"),
        new("Waymarks", Groups[2], "field marker", "FieldMarker"),
        new("Timers", Groups[2], "daily weekly reset", "ContentsInfo"),

        new("Market Board", Groups[3], "buy sell search", "ItemSearch", "ItemSearchResult"),
        new("Shop", Groups[3], "vendor buy exchange", "Shop", "InclusionShop", "ShopExchangeItem", "ShopExchangeCurrency", "FreeShop", "CollectablesShop", "GrandCompanyExchange"),
        new("Retainer List", Groups[3], "summoning bell", "RetainerList"),
        new("Retainer Inventory", Groups[3], "bag", "InventoryRetainer", "InventoryRetainerLarge"),
        new("Retainer Sales", Groups[3], "market selling", "RetainerSellList", "RetainerSell"),

        new("Crafting Log", Groups[4], "recipe", "RecipeNote"),
        new("Synthesis", Groups[4], "crafting", "Synthesis", "SynthesisSimple"),
        new("Gathering Log", Groups[4], "botany mining", "GatheringNote"),
        new("Gathering", Groups[4], "node", "Gathering", "GatheringMasterpiece"),
        new("Fishing Log", Groups[4], "fish guide", "FishingNote", "FishGuide2"),
        new("Bait", Groups[4], "fishing tackle", "Bait"),

        new("Map", Groups[5], "area", "AreaMap"),
        new("Teleport", Groups[5], "aetheryte", "Teleport"),
        new("Aethernet", Groups[5], "aetheryte town", "TelepotTown"),
        new("World Visit", Groups[5], "travel server", "WorldTravelSelect"),
        new("Journal", Groups[5], "quests", "Journal"),
        new("Quest Offer or Reward", Groups[5], "accept complete", "JournalAccept", "JournalResult"),
        new("NPC Talking", Groups[5], "dialogue text", "Talk"),
        new("Choice List", Groups[5], "menu select option", "SelectString", "SelectIconString", "CutSceneSelectString"),
        new("Yes or No Question", Groups[5], "confirm dialog", "SelectYesno"),
        new("Hunting Log", Groups[5], "monster", "MonsterNote"),

        new("Emotes", Groups[6], "emote list", "Emote"),
        new("Minion Guide", Groups[6], "pets", "MinionNoteBook"),
        new("Mount Guide", Groups[6], "mounts", "MountNoteBook"),
        new("Fashion Accessories", Groups[6], "ornament parasol wings", "OrnamentNoteBook"),
        new("Sightseeing Log", Groups[6], "adventure vista", "AdventureNoteBook"),
        new("Achievements", Groups[6], "titles", "Achievement"),
        new("Orchestrion", Groups[6], "music rolls", "Orchestrion", "OrchestrionPlayList"),
        new("Instrument", Groups[6], "bard performance music", "PerformanceMode", "PerformanceModeWide"),
        new("Triple Triad", Groups[6], "cards", "TripleTriad"),
        new("Gold Saucer", Groups[6], "mgp", "GoldSaucerInfo"),
        new("Wondrous Tails", Groups[6], "weekly bingo khloe", "WeeklyBingo"),
        new("Portraits", Groups[6], "banner", "BannerList", "BannerEditor"),

        new("System Configuration", Groups[7], "options", "ConfigSystem"),
        new("Character Configuration", Groups[7], "options", "ConfigCharacter"),
        new("Keybinds", Groups[7], "keys controls", "ConfigKeybind"),
        new("HUD Layout", Groups[7], "ui editor", "_HudLayoutWindow", "_HudLayoutScreen"),
        new("Actions and Traits", Groups[7], "skills abilities", "ActionMenu"),
        new("User Macros", Groups[7], "macro", "Macro"),
        new("System Menu", Groups[7], "escape logout", "SystemMenu"),
    ];

    public static WindowInfo? Find(string? label) => All.FirstOrDefault(w => w.Label.Equals((label ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

    // Words split on |: a name from the list, Any Window, or the game's own name for a window.
    public static bool Open(GameWindows now, string value) => Eval.Words(value).Any(word =>
        word.Equals(Any, StringComparison.OrdinalIgnoreCase) ? now.Titled.Count > 0
        : Find(word) is { } info ? info.Names.Any(now.Names.Contains)
        : now.Names.Contains(word));

    // What is open, in a player's words where there are any.
    public static IReadOnlyList<string> OpenNow(GameWindows now) =>
    [
        .. All.Where(w => w.Names.Any(now.Names.Contains)).Select(w => w.Label)
            .Concat(now.Titled.Where(n => !All.Any(w => w.Names.Contains(n, StringComparer.OrdinalIgnoreCase))))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase),
    ];

    public static IReadOnlyList<WindowInfo> Search(string? text)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. All.Where(w => Array.TrueForAll(words, t => $"{w.Label} {w.Find}".Contains(t, StringComparison.OrdinalIgnoreCase)))];
    }
}
