using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

public static class Eval
{
    // Set by the plugin. Kept as a hook so Eval does not load Dalamud.
    public static Func<string, bool> PluginLoaded { get; set; } = _ => false;

    public static Func<string, PluginInfo?> PluginFind { get; set; } = _ => null;
    // What the plugin answers, or null when it doesn't: not loaded, no such function or setting, or an error.
    public static Func<Card, string?> PluginAnswer { get; set; } = _ => null;
    // For text: a value inside a plugin (plugin, path), and what a function answers (function, part). Null when there is none.
    public static Func<string, string, string?> LiveText { get; set; } = (_, _) => null;
    public static Func<string, string, string?> AskedText { get; set; } = (_, _) => null;
    public static Func<string, PluginHeard?> PluginEvent { get; set; } = _ => null;
    // Seconds since that answer last changed, or null.
    public static Func<Card, string, double?> AnswerChanged { get; set; } = (_, _) => null;
    // What an entry in the server info bar says, or null when it isn't there.
    public static Func<string, string?> InfoBarText { get; set; } = _ => null;
    public static Func<IReadOnlyList<string>> PluginWindows { get; set; } = () => [];
    public static Func<bool> EmotesWatched { get; set; } = () => false;
    // A zone's name by its number, or blank.
    public static Func<uint, string> ZoneName { get; set; } = _ => string.Empty;
    // The same for a duty.
    public static Func<uint, string> DutyName { get; set; } = _ => string.Empty;
    public static Func<uint, string> ItemName { get; set; } = _ => string.Empty;
    public static Func<uint, string> GlassesName { get; set; } = _ => string.Empty;
    public static Func<byte, string> DyeName { get; set; } = _ => string.Empty;

    // "=5057" on a Bags card.
    public static string ItemLabel(string part) =>
        uint.TryParse(part.TrimStart('='), out var id) ? ItemName(id) is { Length: > 0 } known ? known : $"Item {id}" : part;

    public static bool CardMatches(Card card, World world)
    {
        if (world.Pretend?.Invoke(card) == true) return true;
        // No answer is not a "no". Without this, "not busy" would be true for a plugin that isn't even running.
        if (card.Type is CardType.PluginRead or CardType.PluginSetting or CardType.PluginLive && PluginAnswer(card) is null) return false;
        if (card.Type == CardType.MoodleOn && world.Moodles is null) return false;
        if (card.Type == CardType.Dailies && !Dailies.Known(card, world)) return false;
        if (card.Type == CardType.Chance && world.Rolled?.Invoke(card) is null) return false;
        if (CardTable.Find(card.Type)?.Match is not { } match) return false;
        return match(world, card, (card.Value ?? string.Empty).Trim()) != card.Not;
    }

    public static bool SectionMatches(FlowItem flow, Section section, World world)
    {
        var cards = flow.Active(section);
        if (cards.Count == 0) return false;
        if (Steps.In(cards)) return world.Stepped?.Invoke(flow, section) == true;
        return Holds(cards, section == Section.Until ? flow.UntilJoin : flow.WhenJoin, world);
    }

    // The cards on each side of an Or. All of them together when there is none.
    public static List<List<Card>> Sides(List<Card> cards)
    {
        if (!cards.Exists(c => c.Type == CardType.Or)) return [cards];
        var sides = new List<List<Card>> { new() };
        foreach (var card in cards)
        {
            if (card.Type != CardType.Or) sides[^1].Add(card);
            else if (sides[^1].Count > 0) sides.Add([]);
        }
        sides.RemoveAll(s => s.Count == 0);
        return sides;
    }

    // One side of an Or is enough. Within a side, the section's own all or any counts.
    public static bool Holds(List<Card> cards, Join join, World world)
    {
        if (cards.Count == 0) return false;
        if (cards.Exists(c => c.Type == CardType.Or)) return Sides(cards).Exists(side => Holds(side, join, world));
        if (join == Join.Any)
        {
            foreach (var card in cards)
            {
                if (CardMatches(card, world)) return true;
            }
            return false;
        }

        foreach (var card in cards)
        {
            if (!CardMatches(card, world)) return false;
        }
        return true;
    }

    // The cards behind a yes or a no, in words, for the activity log.
    public static string Because(FlowItem flow, Section section, World world, bool on)
    {
        var titles = flow.Active(section).Where(c => c.Type != CardType.Or && CardMatches(c, world) == on).Select(c => c.Title).ToList();
        if (titles.Count == 0) return section.ToString();
        return string.Join(", ", titles.Take(4)) + (titles.Count > 4 ? $", and {titles.Count - 4} more" : string.Empty);
    }

    public static IEnumerable<string> Explain(FlowItem flow, World world)
    {
        yield return "Now: " + world.Line();
        foreach (var section in new[] { Section.When, Section.Until })
        {
            var cards = flow.In(section);
            if (flow.Active(section).Count == 0)
            {
                var empty = cards.Count == 0 ? "is empty" : "has only cards that are off";
                yield return section == Section.When ? $"When {empty}, so this does not start on its own." : $"Until {empty}, so only When going false ends it.";
                continue;
            }

            var join = section == Section.Until ? flow.UntilJoin : flow.WhenJoin;
            var whole = SectionMatches(flow, section, world);
            var need = join == Join.All ? "needs all" : "needs any";
            var means = section == Section.When
                ? whole ? "would start or keep it on" : "keeps it from starting"
                : whole ? "would end it now" : "does not end it";
            yield return $"{(whole ? "yes" : "no")}  {section} ({need}) {means}";
            for (var i = 0; i < cards.Count; i++)
            {
                if (cards[i].Off)
                {
                    yield return $"off  {Catalog.Key(section, i)}  {cards[i].Described} (switched off, not checked)";
                    continue;
                }
                if (cards[i].Type == CardType.Or)
                {
                    yield return "or, any side of this is enough:";
                    continue;
                }
                var on = CardMatches(cards[i], world);
                yield return $"{(on ? "yes" : "no")}  {Catalog.Key(section, i)}  {cards[i].Described}";
            }
        }
    }

    // ---------- what the card table asks ----------

    internal static bool AnyWord(string have, string value) => Words(value).Any(w => w.Equals(have, StringComparison.OrdinalIgnoreCase));

    internal static string[] Words(string value) =>
        value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    // WHM|SCH, or full names. A regular expression is tried on both.
    internal static bool Job(World world, string value)
    {
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(world.JobAbbr, value) || Match.AnyTerm(world.JobName, value);
        foreach (var word in Words(value))
        {
            if (word.Equals(world.JobAbbr, StringComparison.OrdinalIgnoreCase)) return true;
            if (word.Equals(world.JobName, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // First Last, or First Last@World for one home world. Several with a | b, or a /regex/ on First Last@World.
    internal static bool Character(World world, string value)
    {
        if (world.CharacterName.Length == 0) return false;
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(world.CharacterKey, value);
        foreach (var word in Words(value))
        {
            var at = word.IndexOf('@');
            var name = at < 0 ? word : word[..at].Trim();
            if (!name.Equals(world.CharacterName, StringComparison.OrdinalIgnoreCase)) continue;
            if (at < 0 || word[(at + 1)..].Trim().Equals(world.HomeWorldName, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // Limsa: part of a name. #129: that one zone. =129: picked from the list, so every zone with the same name as 129.
    // The game has several copies of some zones, and names change with the game's language. The number covers both.
    internal static bool Zone(World world, string value)
    {
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(world.TerritoryName, value);
        var here = world.TerritoryName;
        foreach (var part in ValueList.Parts(value))
        {
            if (uint.TryParse(part.TrimStart('#', '='), out var id) && id == world.TerritoryId) return true;
            if (here.Length == 0 || part.StartsWith('#')) continue;
            if (part.StartsWith('='))
            {
                var name = id > 0 ? ZoneName(id) : part[1..].Trim();
                if (name.Equals(here, StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (here.Contains(part, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // What a zone in a list is called on the card.
    internal static string ZoneLabel(string part)
    {
        if (!part.StartsWith('=')) return part;
        var name = part[1..].Trim();
        if (!uint.TryParse(name, out var id)) return name;
        return ZoneName(id) is { Length: > 0 } known ? CardTable.Capital(known) : $"Zone {id}";
    }

    internal static bool States(World world, Card card, string value)
    {
        var words = Words(value);
        return words.Length > 0 && (card.All ? words.All(world.Has) : words.Any(world.Has));
    }

    internal static bool Windows(World world, Card card, string value) =>
        card.All && Words(value) is { Length: > 1 } words ? words.All(w => WindowTable.Open(world.Windows, w)) : WindowTable.Open(world.Windows, value);

    // Tank, or Melee DPS for one kind of DPS.
    internal static bool Role(World world, string value) => AnyWord(world.Role, value) || (world.RoleType.Length > 0 && AnyWord(world.RoleType, value));

    // One of these is enough: a kind (dungeon), part of a name, or =123 for a duty picked from the list.
    internal static bool Duty(World world, string value) => ValueList.Parts(value).Exists(part => InDuty(world, part));

    // A picked duty's name, for the card. Kinds are spelled out.
    internal static string DutyLabel(string part)
    {
        if (Catalog.DutyKinds.FirstOrDefault(k => k.Key.Equals(part, StringComparison.OrdinalIgnoreCase)) is { } kind) return kind.Label;
        if (!part.StartsWith('=')) return part;
        var name = part[1..].Trim();
        if (!uint.TryParse(name, out var id)) return name;
        return DutyName(id) is { Length: > 0 } known ? CardTable.Capital(known) : $"Duty {id}";
    }

    // The number covers other game languages. The name covers duties the game has more than one copy of.
    internal static bool DutyNamed(string name, string value, uint here = 0)
    {
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(name, value);
        return ValueList.Parts(value).Exists(part =>
        {
            if (!part.StartsWith('=')) return name.Contains(part, StringComparison.OrdinalIgnoreCase);
            var want = part[1..].Trim();
            if (uint.TryParse(want, out var id))
            {
                if (here > 0 && id == here) return true;
                want = DutyName(id);
            }
            return want.Length > 0 && want.Equals(name, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static bool InDuty(World world, string value)
    {
        var inDuty = world.Has("InDuty");
        return value.ToLowerInvariant() switch
        {
            "in" or "yes" or "true" or "solid" => inDuty,
            "out" or "no" or "false" or "none" => !inDuty,
            "queue" => world.Has("InQueue") || world.Has("DutyReady"),
            "any" => inDuty || world.Has("InQueue") || world.Has("DutyReady"),
            "dungeon" => inDuty && world.Places.Contains("Dungeon"),
            "trial" => inDuty && world.Places.Contains("Trial"),
            "raid" => inDuty && world.Places.Contains("Raid"),
            "alliance" => inDuty && (world.Places.Contains("Alliance") || world.Alliance),
            "pvp" => world.Has("PvP"),
            "deep" => world.Has("DeepDungeon"),
            "field" => world.Places.Contains("Field"),
            _ => inDuty && (world.Places.Contains(value) || DutyNamed(world.TerritoryName, value) || DutyNamed(world.DutyName, value, world.DutyId)),
        };
    }

    internal static bool Time(World world, string value)
    {
        if (value.StartsWith("et ", StringComparison.OrdinalIgnoreCase))
            return Match.Clock(world.EorzeaHour, world.EorzeaMinute, value);
        return Match.Clock(world.LocalHour, world.LocalMinute, value);
    }

    public const string Soon = "soon";
    public const int WeatherMinutes = 10;

    internal static bool Weather(World world, Card card, string value)
    {
        if (card.Option != Soon) return Weather(world, value);
        var most = card.Number > 0 ? card.Number : WeatherMinutes;
        return value.Length > 0 && world.WeatherAhead.Any(a => a.Minutes <= most
            && (Match.IsRegex(value, out _) ? Match.AnyTerm(a.Weather, value) : Words(value).Contains(a.Weather, StringComparer.OrdinalIgnoreCase)));
    }

    internal static bool Weather(World world, string value)
    {
        if (value.Length == 0) return false;
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(world.Weather, value);
        foreach (var part in value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (uint.TryParse(part, out var id) ? id == world.WeatherId : world.Weather.Equals(part, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static bool Mount(World world, string value)
    {
        var mounted = world.Has("Mounted");
        return value.ToLowerInvariant() switch
        {
            "" or "any" => mounted,
            "none" => !mounted,
            "flying" => world.Has("Flying"),
            _ => mounted && Match.AnyOf(world.Mount, value),
        };
    }

    internal static bool Status(World world, string value)
    {
        if (value.Length == 0) return false;
        if (Match.IsRegex(value, out _)) return Match.AnyTerm(world.OnlineStatus, value);
        foreach (var part in value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (world.OnlineStatus.Equals(part, StringComparison.OrdinalIgnoreCase)) return true;
            var alias = Catalog.StatusAlias(part);
            if (alias.Length > 0 && world.OnlineStatus.Contains(alias, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // "<50%" compares the percent, "<8000" the number. Who: me, target, party-any (someone else), party-all (everyone, you too).
    public static bool Stat(Unit unit, string stat, string spec)
    {
        if (!unit.Present) return false;
        var (now, max) = unit.Stat(stat);
        if (max <= 0) return false;
        var text = spec.Trim();
        if (text.Contains('%')) return Match.Number((int)Math.Floor(now * 100.0 / max), text.Replace("%", string.Empty));
        return Match.Number(now, text);
    }

    internal static bool Vitals(World world, Card card, string value)
    {
        var stat = card.Option.Length == 0 ? "hp" : card.Option;
        return (card.Extra.Length == 0 ? "me" : card.Extra) switch
        {
            "target" => Stat(world.TargetUnit, stat, value),
            "party-any" => world.Party.Any(u => Stat(u, stat, value)),
            "party-all" => Stat(world.Me, stat, value) && world.Party.All(u => !u.Present || Stat(u, stat, value)),
            _ => Stat(world.Me, stat, value),
        };
    }

    public static bool HasEffect(Unit unit, string value, bool all = false) => unit.Present && HasEffect(unit.Effects, value, all);

    public static bool HasEffect(IReadOnlyList<string> effects, string value, bool all = false)
    {
        if (value.Length == 0) return false;
        if (Match.IsRegex(value, out _)) return effects.Any(e => Match.AnyTerm(e, value));
        var words = Words(value);
        return words.Length > 0 && (all ? words.All(Has) : words.Any(Has));

        bool Has(string word) => effects.Any(e => e.Equals(word, StringComparison.OrdinalIgnoreCase));
    }

    // Number, when set, is how many seconds may be left on it at most.
    internal static bool HasEffect(Unit unit, Card card) =>
        unit.Present && HasEffect(card.Number > 0 ? unit.EndingIn(card.Number) : unit.Effects, card.Value.Trim(), card.All);

    internal static bool Effect(World world, Card card) => (card.Extra.Length == 0 ? "me" : card.Extra) switch
    {
        "target" => HasEffect(world.TargetUnit, card),
        "party" => HasEffect(world.Me, card) || world.Party.Any(u => HasEffect(u, card)),
        "party-others" => world.Party.Any(u => HasEffect(u, card)),
        _ => HasEffect(world.Me, card),
    };

    // Seconds in Number, minimum in Value (blank, 5000, or 10% of max HP), source in Option.
    internal static bool Hurt(World world, Card card, string value)
    {
        var window = card.Number > 0 ? card.Number : 3;
        if (world.HurtAgoSec > window) return false;
        if (card.Option == "player" && !world.HurtByPlayer) return false;
        if (card.Option == "npc" && world.HurtByPlayer) return false;
        if (value.Length == 0) return true;
        if (value.EndsWith('%') && int.TryParse(value.TrimEnd('%').Trim(), out var pct))
            return world.Me.MaxHp > 0 && world.HurtAmount * 100 >= pct * world.Me.MaxHp;
        return int.TryParse(value, out var min) && world.HurtAmount >= min;
    }

    // Seconds in Number, channels in Option, sender in Extra, message in Value. Permanent counts your own lines.
    internal static bool Chat(World world, Card card, string value) =>
        ChatLine(world, card.Option, card.Extra, value, card.Number > 0 ? card.Number : 5, card.Permanent) is not null;

    // The newest chat line of the last few seconds that fits: channels, sender, and words, each blank for any.
    internal static ChatLine? ChatLine(World world, string? channel, string? from, string value, int window, bool mine)
    {
        var channels = Words(channel ?? string.Empty);
        var anyChannel = channels.Length == 0 || channels.Any(c => c.Equals("any", StringComparison.OrdinalIgnoreCase));
        var sender = (from ?? string.Empty).Trim();
        ChatLine? newest = null;
        foreach (var line in world.Chat)
        {
            if (line.AgeSec > window) continue;
            if (line.Mine && !mine) continue;
            if (!anyChannel && !channels.Any(c => c.Equals(line.Channel, StringComparison.OrdinalIgnoreCase))) continue;
            if (sender.Length > 0 && !Sender(line.Sender, sender)) continue;
            if (value.Length > 0 && !Match.AnyTerm(line.Text, value)) continue;
            if (newest is null || line.AgeSec <= newest.AgeSec) newest = line;
        }
        return newest;
    }

    // Something of this kind in the last few seconds. Option picks the sort (blank or any for all), who the players.
    internal static bool Happened(World world, Card card, string kind, string? who, string place = "") => Moment(world, card, kind, who, place) is not null;

    // The newest one that fits.
    internal static Moment? Moment(World world, Card card, string kind, string? who, string place = "")
    {
        var window = CardTable.Seconds(card);
        var sorts = Words(card.Option ?? string.Empty);
        var any = sorts.Length == 0 || sorts.Any(s => s.Equals("any", StringComparison.OrdinalIgnoreCase));
        var names = (who ?? string.Empty).Trim();
        return world.Happened.Where(m => m.Kind == kind && m.AgeSec <= window
            && (any || sorts.Any(s => s.Equals(m.What, StringComparison.OrdinalIgnoreCase)))
            && (names.Length == 0 || Sender(m.Who, names))
            && (place.Length == 0 || DutyNamed(m.Who, place))).MinBy(m => m.AgeSec);
    }

    internal static int CommendsWithin(World world, int seconds) =>
        world.Happened.Where(m => m.Kind == Moments.Commended && m.AgeSec <= seconds).Sum(m => m.Count);

    // Seconds in Number, who in Option (on-me, by-me, near), sender in Extra, emote names in Value (blank or any for any).
    internal static bool Emote(World world, Card card, string value) => EmoteLine(world, card, value) is not null;

    // The newest one that fits.
    internal static EmoteLine? EmoteLine(World world, Card card, string value)
    {
        EmoteLine? newest = null;
        var window = card.Number > 0 ? card.Number : 5;
        var who = (card.Option ?? string.Empty).Trim();
        var sender = (card.Extra ?? string.Empty).Trim();
        var names = Words(value);
        var anyEmote = names.Length == 0 || names.Any(n => n.Equals("any", StringComparison.OrdinalIgnoreCase));
        foreach (var line in world.Emotes)
        {
            if (line.AgeSec > window) continue;
            var fits = who switch
            {
                "by-me" => line.ByMe,
                "near" => !line.ByMe,
                _ => line.OnMe && !line.ByMe,
            };
            if (!fits) continue;
            if (sender.Length > 0 && who != "by-me" && !Sender(line.Who, sender)) continue;
            if (!anyEmote && !names.Any(n => EmoteIs(line, n))) continue;
            if (newest is null || line.AgeSec <= newest.AgeSec) newest = line;
        }
        return newest;
    }

    public static bool EmoteIs(EmoteLine line, string name)
    {
        var want = name.Trim().TrimStart('/');
        return want.Equals(line.Name, StringComparison.OrdinalIgnoreCase)
            || (line.Command.Length > 0 && want.Equals(line.Command, StringComparison.OrdinalIgnoreCase));
    }

    // Exact names, so a sender of Bob does not let Bobby in. A regex is used as written.
    public static bool Sender(string who, string spec)
    {
        if (Match.IsRegex(spec, out _)) return Match.AnyTerm(who, spec);
        var name = who.Split('@')[0].Trim();
        // An invite with no name on it is from nobody on the list.
        return name.Length > 0 && Words(spec).Any(w => w.TrimStart('=').Split('@')[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    internal static bool Target(World world, string value)
    {
        var text = value.ToLowerInvariant();
        if (text is "any") return world.Target != "none";
        return world.Target.Equals(text, StringComparison.OrdinalIgnoreCase);
    }
}
