using System;
using System.Linq;

namespace Starflow;

// What the Player Action card can do, and to whom. Looking at someone runs right away. Anything they would notice as
// a message or a request asks you first, each time. No Dalamud types, so it can be tested.
public static class PlayerActs
{
    public static readonly string[] Keys = ["examine", "plate", "emote", "face", "target", "focus", "mark", "tell", "invite", "friend", "meld", "blacklist"];
    public static readonly string[] Names = ["Examine", "View Adventurer Plate", "Emote", "Face Them", "Target Them", "Focus Target", "Mark",
        "Send Tell", "Invite to Party", "Send Friend Request", "Request Meld", "Add to Blacklist"];

    public static readonly string[] WhoKeys = ["target", "who", "targeter", "emoter", "teller", "near", "music"];
    public static readonly string[] WhoNames = ["Your Target", "Whoever Set Off This Flow", "Whoever Targets You", "Whoever Last Emoted at You", "Whoever Last Sent You a Tell", "The Nearest Player", "The Nearest Musician"];

    public static readonly string[] Signs = ["attack1", "attack2", "attack3", "attack4", "attack5", "bind1", "bind2", "bind3", "ignore1", "ignore2", "square", "circle", "cross", "triangle", "clear"];

    // Someone picked earlier, kept as =Name@World while the prompt waits.
    private const char Fixed = '=';

    public static string Key(Card card) => Array.Find(Keys, k => k.Equals((card.Option ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) ?? Keys[0];

    public static bool AsksFirst(string key) => key is "tell" or "invite" or "friend" or "meld" or "blacklist";

    public static string Name(string key) => Names[Math.Max(0, Array.IndexOf(Keys, key))];

    public static string? Gap(Card card) => Key(card) switch
    {
        "tell" when string.IsNullOrWhiteSpace(card.Value) => "message",
        "emote" when string.IsNullOrWhiteSpace(card.Value) => "emote",
        "mark" when string.IsNullOrWhiteSpace(card.Value) => "sign",
        _ => null,
    };

    public static string Chip(Card card)
    {
        var key = Key(card);
        var text = key is "emote" or "mark" && !string.IsNullOrWhiteSpace(card.Value) ? $"{Name(key)} {card.Value.Trim()}" : Name(key);
        var who = (card.Extra ?? string.Empty).Trim();
        return $"{text}: {(who.StartsWith(Fixed) ? who[1..].Split('@')[0] : People.Name(WhoKeys, WhoNames, Who(card)))}";
    }

    public static string Who(Card card) => Array.Find(WhoKeys, k => k.Equals((card.Extra ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) ?? WhoKeys[0];

    // Name, home world when known, and the player if the game has them loaded.
    public sealed record Found(string Name, string World, Person? Person)
    {
        public string Key => World.Length == 0 ? Name : Name + "@" + World;
    }

    public static Found? Find(Card card, World w, out string why)
    {
        why = string.Empty;
        var extra = (card.Extra ?? string.Empty).Trim();
        if (extra.StartsWith(Fixed))
        {
            var parts = extra[1..].Split('@', 2);
            return Named(parts[0], parts.Length > 1 ? parts[1] : string.Empty, w);
        }
        var who = Who(card);
        var person = who switch
        {
            "target" => w.People.Find(p => p.IsTarget),
            "near" => w.People.MinBy(p => p.Far),
            "music" => w.People.Where(p => p.Music).MinBy(p => p.Far),
            _ => null,
        };
        if (person is not null) return new Found(person.Name, person.World, person);
        if (who == "who" && w.About.Length > 0)
        {
            var about = w.About.Split('@', 2);
            return Named(about[0], about.Length > 1 ? about[1] : string.Empty, w);
        }
        var name = who switch
        {
            "targeter" => w.Targeters.FirstOrDefault(),
            "emoter" => w.LastEmoteOnMe?.Who,
            "teller" => w.LastTell?.Sender,
            _ => null,
        };
        if (!string.IsNullOrWhiteSpace(name)) return Named(name, string.Empty, w);
        why = who switch
        {
            "target" => "Your target is not a player.",
            "who" => "No player has set off this flow yet.",
            "targeter" => "Nobody is targeting you.",
            "emoter" => "Nobody has used an emote on you lately.",
            "teller" => "No tell has come in lately.",
            "music" => "Nobody around you is playing music.",
            _ => "Nobody is around you.",
        };
        return null;
    }

    private static Found Named(string name, string world, World w)
    {
        var person = w.People.Find(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && (world.Length == 0 || p.World.Length == 0 || p.World.Equals(world, StringComparison.OrdinalIgnoreCase)));
        if (world.Length == 0) world = person?.World ?? (w.Worlds.TryGetValue(name, out var known) ? known : string.Empty);
        return new Found(name, world, person);
    }

    public static bool Settled(Card card) => (card.Extra ?? string.Empty).TrimStart().StartsWith(Fixed);

    // The same card with the player and the words settled, for the prompt or for after a fight.
    public static Card Settle(Card card, Found who, string text) => new()
    {
        Id = card.Id, Section = card.Section, Type = card.Type, Option = card.Option, Value = text, Extra = Fixed + who.Key,
    };

    // The text command, once they are your target. Null for the ones that are not a command.
    public static string? Command(string key, string value) => key switch
    {
        "face" => "/facetarget",
        "mark" when Signs.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase) => $"/marking {value.Trim().ToLowerInvariant()} <t>",
        "invite" => "/invite <t>",
        "friend" => "/friendlist add <t>",
        "meld" => "/meldrequest <t>",
        "blacklist" => "/blacklist add <t>",
        _ => null,
    };
}
