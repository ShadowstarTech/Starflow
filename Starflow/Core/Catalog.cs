using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// The + Add list, new cards, and what a card or flow still needs. The cards themselves are in the Cards folder.
public static class Catalog
{
    public static readonly string[] Places = Alpha(
    [
        "Town", "Overworld", "Inn", "Dungeon", "Trial", "Raid", "Alliance", "Housing",
        "PvP", "GoldSaucer", "DeepDungeon", "Field", "Sanctuary", "Indoor",
    ]);

    // DPS is all three kinds of it.
    public static readonly IReadOnlyList<ListItem> Roles =
    [
        new("Tank", "Tank"), new("Healer", "Healer"), new("DPS", "DPS", string.Empty, "Any kind of DPS."),
        new(MeleeDps, MeleeDps), new(PhysicalDps, PhysicalDps), new(MagicalDps, MagicalDps),
        new("Crafter", "Crafter"), new("Gatherer", "Gatherer"),
    ];

    private const string MeleeDps = "Melee DPS";
    private const string PhysicalDps = "Physical Ranged DPS";
    private const string MagicalDps = "Magical Ranged DPS";

    // From the game's job sheet: 2 is melee, 3 is ranged, and a main stat of 4 is intelligence.
    public static string RoleType(string role, int kind, int stat) => role != "DPS" ? string.Empty : kind == 2 ? MeleeDps : stat == 4 ? MagicalDps : PhysicalDps;

    public static string[] Alpha(string[] items)
    {
        Array.Sort(items, StringComparer.OrdinalIgnoreCase);
        return items;
    }

    // The Duty card's own words. The first three say it all, so they stand alone.
    public static readonly IReadOnlyList<ListItem> DutyKinds =
    [
        new("in", "Any Duty", DutyGroup, "In a duty of any kind.", Alone: true), new("out", "Not in a Duty", DutyGroup, Alone: true),
        new("any", "Any Duty or the Queue", DutyGroup, Alone: true), new("queue", "In the Queue", DutyGroup, "Waiting, or the duty is ready.", Word: true),
        new("dungeon", "Any Dungeon", DutyGroup, Word: true), new("trial", "Any Trial", DutyGroup, Word: true), new("raid", "Any Raid", DutyGroup, Word: true),
        new("alliance", "Any Alliance Raid", DutyGroup, Word: true), new("deep", "Any Deep Dungeon", DutyGroup, Word: true),
        new("field", "Any Field Operation", DutyGroup, Find: "eureka bozja occult crescent", Word: true), new("pvp", "Any PvP", DutyGroup, Word: true),
    ];

    private const string DutyGroup = "By Kind";

    public static readonly string[] Targets = ["none", "any", "player", "npc"];

    public static readonly string[] Groups = ["solo", "light", "full", "alliance", "party"];

    public static readonly string[] Accounts = ["home", "visiting"];

    public static readonly string[] StatusTokens = ["online", "away", "busy", "rp", "lfp", "meld"];

    public static readonly string[] ScheduleModes = ["always", "daily", "weekly", "once"];

    private static readonly IReadOnlyList<CardInfo> Conditions = Listed(true);
    private static readonly IReadOnlyList<CardInfo> Doing = Listed(false);

    private static IReadOnlyList<CardInfo> Listed(bool condition) =>
        [.. CardTable.All.Where(c => c.Condition == condition && !c.Unlisted).OrderBy(c => c.Label, StringComparer.OrdinalIgnoreCase)];

    public static IReadOnlyList<CardInfo> For(Section section) => section is Section.When or Section.Until ? Conditions : Doing;

    // Heading order in the + Add list.
    public static IReadOnlyList<string> Headings(Section section) => section is Section.When or Section.Until
        ? ["You", "Where", "People", "Time", "Venue", "When Something Happens", "Reactions", "Plugins", "Flows"]
        : ["Basics", "Alerts", "Status", "Looks", "People", "Venue", "Plugins", "Flows", "Travel and Session"];

    // Cards whose label, hint, or group holds every word of the search, best first: label starts with it,
    // then label contains it, then the rest. An empty search returns the whole list.
    public static IReadOnlyList<CardInfo> Search(Section section, string? text)
    {
        var all = For(section);
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return all;
        var hits = new List<(int Rank, CardInfo Card)>();
        foreach (var card in all)
        {
            var haystack = $"{card.Label} {card.Hint} {card.Group} {card.Find}";
            if (!Array.TrueForAll(words, w => haystack.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
            var rank = card.Label.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0
                : card.Label.Contains(words[0], StringComparison.OrdinalIgnoreCase) ? 1 : 2;
            hits.Add((rank, card));
        }
        hits.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : string.Compare(a.Card.Label, b.Card.Label, StringComparison.OrdinalIgnoreCase));
        return hits.ConvertAll(h => h.Card);
    }

    public static Card Make(Section section, string type)
    {
        var card = new Card { Section = section, Type = type };
        CardTable.Find(type)?.Start?.Invoke(card);
        return card;
    }

    // The words on a card, with everything it could pick. For looking a flow over before you add it.
    public static string Spelled(Card card) => RandomPick.On(card) ? $"{card.Title} ({string.Join(" / ", RandomPick.Pool(card))})" : card.Title;

    // What a card still needs, or null when it is ready. The flow stays off until these are filled.
    public static string? Missing(Card card)
    {
        if (CardTable.Find(card.Type) is not { } info) return "newer Starflow";
        // With several values, each one has to be able to run.
        foreach (var one in RandomPick.Each(card))
        {
            if (info.Gap?.Invoke(one) is { } gap) return gap;
        }
        return info.Condition && !info.BlankOk && string.IsNullOrWhiteSpace(card.Value) ? "value" : null;
    }

    // The search box over the list: a flow by its name or notes, or by what its cards say and the plugins they use.
    public static bool Finds(FlowItem flow, string search)
    {
        search = search.Trim();
        return Has(flow.Name) || Has(flow.Notes) || flow.Cards.Exists(c => Has(c.Described) || Has(c.Label) || Has(CardTable.Find(c.Type)?.Label) || Has(c.Value) || PluginsOf(c).Any(Has));

        bool Has(string? text) => text is not null && text.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    // Other flows that are switched on and change the same thing as this card.
    public static List<FlowItem> AlsoChange(FlowItem flow, Card card, IEnumerable<FlowItem> all)
    {
        if (card.Section != Section.Do || card.Off || Engine.SlotKey(card) is not { } slot) return [];
        return [.. all.Where(f => f.Id != flow.Id && f.Enabled && f.Cards.Exists(c => c.Section == Section.Do && !c.Off && Engine.SlotKey(c) == slot)).OrderByDescending(f => f.Priority)];
    }

    public static List<string> Missing(FlowItem flow)
    {
        var list = new List<string>();
        var reactive = IsReactive(flow);
        foreach (var section in new[] { Section.When, Section.Do, Section.Until, Section.After })
        {
            var cards = flow.In(section);
            for (var i = 0; i < cards.Count; i++)
            {
                if (cards[i].Off) continue;
                var gap = Missing(cards[i]);
                if (gap is not null) list.Add($"{Key(section, i)} needs a {gap}");
                if (cards[i].Type == CardType.Chance && cards[i].WaitMs <= 0 && Chances.Alone(flow, section))
                    list.Add($"{Key(section, i)} needs a Roll Again time, as no other card sets it off");
                if (cards[i].Type == CardType.Or && !cards[i].Off && (cards.Take(i).All(c => c.Off || c.Type == CardType.Or) || cards.Skip(i + 1).All(c => c.Off || c.Type == CardType.Or)))
                    list.Add($"{Key(section, i)} needs a card above it and one below it");
                if (cards[i].Type == CardType.Otherwise && cards.Take(i).LastOrDefault(c => !c.Off && c.Type is CardType.OnlyIf or CardType.EitherWay or CardType.Otherwise)?.Type != CardType.OnlyIf)
                    list.Add($"{Key(section, i)} needs an Only If above it");
                if (cards[i].Type == CardType.OnlyIf && !cards.Skip(i + 1).Any(c => !c.Off))
                    list.Add($"{Key(section, i)} needs a card below it");
                if (Steps.IsOne(cards[i]) && Steps.Alone(flow, section, cards[i]))
                    list.Add($"{Key(section, i)} needs a {(cards[i].Type == CardType.Times ? "card beside it to count" : "card above it and one below it")}");
                if (reactive && cards[i].Type == CardType.Command && RandomPick.Each(cards[i]).Any(c => IsCombatCommand(c.Value)))
                    list.Add($"{Key(section, i)} uses an action or macro, which a flow that repeats, or reacts to play, people, or places, holds off on");
                if (reactive && cards[i].Type == CardType.PluginCall && IsCombatPlugin(cards[i].Value))
                    list.Add($"{Key(section, i)} calls a combat plugin, which a flow that repeats, or reacts to play, people, or places, holds off on");
            }
        }
        return list;
    }

    public static string Label(Card card)
    {
        var info = CardTable.Find(card.Type);
        var text = (card.Not ? "Not " : string.Empty) + (info?.Chip?.Invoke(card) ?? info?.Label ?? card.Type);
        if (RandomPick.Can(card) && SavedLists.NameOf(card) is { Length: > 0 } list) text = $"{info!.Label}: {list}";
        else if (RandomPick.On(card)) text += $", or {RandomPick.Pool(card).Count - 1} more";
        return card.Keep && CardType.IsSlotted(card) ? text + " (Keep)" : text;
    }

    public static string Key(Section section, int index)
    {
        var prefix = section switch
        {
            Section.When => "W",
            Section.Do => "D",
            Section.Until => "U",
            Section.After => "A",
            _ => "C",
        };
        return prefix + (index + 1);
    }

    // Short words a person types, mapped to a piece of the status name the client shows.
    public static string StatusAlias(string word) => (word ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "away" or "afk" => "Away",
        "rp" or "roleplaying" or "role-playing" => "Role",
        "lfp" or "lookingforparty" => "Party",
        "meld" or "lookingtomeld" => "Meld",
        "busy" => "Busy",
        "online" => "Online",
        var other => other,
    };

    public static FlowItem DutyTemplate()
    {
        var flow = new FlowItem
        {
            Name = "Duty",
            Enabled = false,
            Mode = RunMode.Auto,
            OnStop = StopMode.Revert,
            Priority = 10,
            IgnoreQuiet = true,
            Notes = "Fill the collection names, then turn the flow on. Do swaps the town collection for the duty one. After swaps them back. Add settings and macros to Do; Revert puts the settings back when you leave.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "InDuty" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Collection, Value = "", Flag = false });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Collection, Value = "", Flag = true });
        flow.Cards.Add(new Card { Section = Section.After, Type = CardType.Collection, Value = "", Flag = false });
        flow.Cards.Add(new Card { Section = Section.After, Type = CardType.Collection, Value = "", Flag = true });
        return flow;
    }

    public static FlowItem TownTemplate()
    {
        var flow = new FlowItem
        {
            Name = "Town",
            Enabled = false,
            Mode = RunMode.Auto,
            OnStop = StopMode.Revert,
            Priority = 0,
            Notes = "Turns on in town, off in a duty. Fill the comment, or swap it for the status, design, or command you want.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Place, Value = "Town" });
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "InDuty", Not = true });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.SearchComment, Value = "", Back = true });
        flow.Cards.Add(new Card { Section = Section.After, Type = CardType.Notice, Value = "Town flow ended." });
        return flow;
    }

    public static FlowItem LoggedOutTemplate()
    {
        var flow = new FlowItem
        {
            Name = "Character Select",
            Enabled = false,
            Mode = RunMode.Auto,
            OnStop = StopMode.Revert,
            Priority = 5,
            Notes = "Pick the same plugin in both cards, then turn the flow on. The plugin is on at the title screen and character select, and turns off once a character is in.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = "LoggedOut" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.PluginSet, Value = "", Flag = true });
        flow.Cards.Add(new Card { Section = Section.After, Type = CardType.PluginSet, Value = "", Flag = false });
        return flow;
    }

    public static FlowItem HousingTemplate()
    {
        var flow = new FlowItem
        {
            Name = "At home",
            Enabled = false,
            Mode = RunMode.Auto,
            OnStop = StopMode.Revert,
            Priority = 5,
            Notes = "Pick the district, ward, and plot, and fill the comment. Then turn the flow on.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Housing, Value = "House||0|0" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Online, Value = "rp" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.SearchComment, Value = "", Back = true });
        return flow;
    }

    public static FlowItem ScheduleTemplate()
    {
        var flow = new FlowItem
        {
            Name = "Evening",
            Enabled = false,
            Mode = RunMode.Ask,
            OnStop = StopMode.Revert,
            Priority = 0,
            Notes = "Set the window and fill the command. Prompt mode offers it once per window.",
        };
        flow.Cards.Add(new Card { Section = Section.When, Type = CardType.Schedule, Value = "weekly mon,tue,wed,thu,fri 20:00-23:00" });
        flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.Command, Value = "", Repeat = 1, WaitMs = 400 });
        flow.Cards.Add(new Card { Section = Section.After, Type = CardType.Notice, Value = "Evening window closed." });
        return flow;
    }

    // Plugins a card needs to be there. A Plugin state card needs none: asking about a plugin that is missing is its job.
    public static IEnumerable<string> PluginsOf(Card card)
    {
        var name = CardTable.Find(card.Type)?.Needs?.Invoke(card);
        if (!string.IsNullOrWhiteSpace(name)) yield return name.Trim();
    }

    // Commands that use actions or run macros. A flow that reacts to HP, effects, enmity, damage, or chat cannot send them,
    // so Starflow stays a setup tool and does not fight for you.
    public static readonly string[] CombatCommands =
    [
        "/ac", "/action", "/pvpaction", "/pvpac", "/blueaction", "/petaction", "/pac", "/gaction", "/generalaction",
        "/macro", "/bac",
    ];

    public static bool IsCombatCommand(string command)
    {
        var head = (command ?? string.Empty).Trim().Split(' ', 2)[0].ToLowerInvariant();
        if (head.Length > 0 && !head.StartsWith('/')) head = "/" + head;
        return Array.IndexOf(CombatCommands, head) >= 0;
    }

    // Plugins that fight for you. A flow that reacts to play cannot call them, and a flow that reacts to them counts as reactive.
    public static readonly string[] CombatPlugins = ["RotationSolver", "WrathCombo", "XIVSlothCombo", "BossMod"];

    public static bool IsCombatPlugin(string? function) =>
        Array.Exists(CombatPlugins, p => IpcNames.Prefix(function).StartsWith(p, StringComparison.OrdinalIgnoreCase));

    // Whether a flow uses an action, a macro, or a plugin that fights. Only you switch those: a card could do it at the
    // moment something in a fight asks for it.
    public static bool Fights(FlowItem flow) =>
        flow.Cards.Exists(c => !c.Off && ((c.Type == CardType.Command && RandomPick.Each(c).Any(e => IsCombatCommand(e.Value)))
            || (c.Type == CardType.PluginCall && IsCombatPlugin(c.Value))));

    public static bool IsReactive(FlowItem flow) =>
        // These let a list look around or go on by itself, so it counts as reacting.
        flow.Cards.Exists(c => !c.Off && c.Type is CardType.OnlyIf or CardType.WaitUntil or CardType.Again) ||
        flow.Cards.Exists(c => !c.Off && c.Section is Section.When or Section.Until && 
            (CardType.IsReactive(c.Type) || (c.Type is CardType.PluginRead or CardType.PluginEvent && IsCombatPlugin(c.Value))));
}
