using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// One thing that really happened, and the card that catches the next one like it.
public sealed record FeedLine(string Text, double AgeSec, string Type, string Option = "", string Value = "")
{
    public string Ago => AgeSec < 60 ? $"{Math.Floor(AgeSec):0} sec ago" : $"{Math.Floor(AgeSec / 60):0} min ago";

    public Card Make(Section section)
    {
        var card = Catalog.Make(section, Type);
        if (Option.Length > 0) card.Option = Option;
        if (Value.Length > 0) card.Value = Value;
        return card;
    }
}

// The live list under + Add: the newest things that happened, from everything Starflow watches.
// No Dalamud types, so it can be tested.
public static class Feed
{
    public const int Max = 10;

    public static List<FeedLine> Latest(World w, int count = Max) =>
        [.. Tells(w).Concat(Emotes(w)).Concat(Health(w)).Concat(w.Happened.Where(m => m.Kind != Moments.Screen).Select(Line)).OrderBy(l => l.AgeSec).Take(count)];

    // Who it was from, not what it said.
    private static IEnumerable<FeedLine> Tells(World w) =>
        w.Chat.Where(l => l.Channel == "tell" && !l.Mine).Select(l => new FeedLine($"Tell from {Name(l.Sender)}", l.AgeSec, CardType.Tell));

    // Yours and the ones at you. Everyone else's would push the rest out in a busy place.
    private static IEnumerable<FeedLine> Emotes(World w) =>
        w.Emotes.Where(e => e.ByMe || e.OnMe).Select(e => e.ByMe
            ? new FeedLine($"You used {e.Name}", e.AgeSec, CardType.Emote, "by-me", e.Name)
            : new FeedLine($"{Name(e.Who)} used {e.Name} on you", e.AgeSec, CardType.Emote, "on-me", e.Name));

    // Small hits are left out, and so are hits on players outside your party.
    private static IEnumerable<FeedLine> Health(World w) =>
        w.Health.Where(l => l.What != "hit" || (l.Side != "near" && l.Share >= HealthWatch.UsualHit)).Select(l =>
        {
            var who = l.Side switch { "me" => "me", "party" => "party-others", _ => "near" };
            var text = l.Side != "me" ? HealthWatch.Line(l) : l.What switch
            {
                "down" => "You went down",
                "raised" => "You got back up",
                _ => $"You lost {l.Share}% of your HP",
            };
            return new FeedLine(text, l.AgeSec, CardType.HealthChange, $"{l.What}|{who}");
        });

    private static FeedLine Line(Moment m)
    {
        var who = Name(m.Who);
        return m.Kind switch
        {
            Moments.Invited => new($"{HappenedCards.Name(HappenedCards.InviteKeys, HappenedCards.InviteNames, m.What)}{Asked(m.What)}{CardTable.From(who)}", m.AgeSec, CardType.Invited, m.What),
            Moments.Friend => new($"{who} logged {(m.What == "off" ? "out" : "in")}", m.AgeSec, CardType.Friend, m.What),
            Moments.Party => new(HappenedCards.Name(HappenedCards.PartyKeys, HappenedCards.PartyNames, m.What) + (who.Length > 0 ? $": {who}" : string.Empty), m.AgeSec, CardType.PartyChange, m.What),
            Moments.Arrived => new(m.What switch { "world" => $"Travelled to {who}", "login" => $"Logged in as {who}", _ => $"Arrived in {who}" }, m.AgeSec, CardType.Arrived, m.What),
            Moments.Commended => new(m.Count == 1 ? "1 commendation" : $"{m.Count} commendations", m.AgeSec, CardType.Commended),
            Moments.Moodle => new($"Moodle {who}: {HappenedCards.Name(MoodleChanges.Keys, MoodleChanges.Names, m.What).ToLowerInvariant()}", m.AgeSec, CardType.MoodleMoment, m.What),
            Moments.Sync => new($"{HappenedCards.Name(SyncAsks.PluginKeys, SyncAsks.PluginNames, m.What)} pair request{CardTable.From(m.Who)}", m.AgeSec, CardType.PairAsk, m.What),
            Moments.Item => new($"Got {m.Count:N0} {m.Who}", m.AgeSec, CardType.GotItem, string.Empty, "=" + m.What),
            Moments.Level => new($"{m.Who} reached level {m.Count}", m.AgeSec, CardType.LevelUp),
            Moments.Look => new(HappenedCards.Name(HappenedCards.LookKeys, HappenedCards.LookNames, m.What), m.AgeSec, CardType.LookChange, m.What),
            _ => new(HappenedCards.Name(HappenedCards.DutyKeys, HappenedCards.DutyNames, m.What) + (who.Length > 0 ? $": {who}" : string.Empty), m.AgeSec, CardType.DutyMoment, m.What),
        };
    }

    private static string Asked(string what) => what is "trade" or "duel" or "ready" or "friend" or "any" ? string.Empty : " invite";

    private static string Name(string who) => who.Split('@')[0];
}
