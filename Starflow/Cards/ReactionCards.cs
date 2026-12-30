using System;
using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: moment-to-moment play, chat, and emotes. These flows can't send combat actions.
internal static class ReactionCards
{
    private const string Group = "Reactions";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Vitals, "HP, MP, GP, CP", "Yours, your target's, or the party's", Group) with
        {
            Find = "number percent health",
            Reactive = true,
            Start = c => { c.Option = "hp"; c.Extra = "me"; c.Value = "<50%"; },
            Match = Eval.Vitals,
            About = (w, c) => c.Extra switch
            {
                "target" => w.People.Find(p => p.IsTarget)?.Key,
                "party-any" => w.Party.Where(u => Eval.Stat(u, Or(c.Option, "hp"), c.Value.Trim())).MinBy(u => (double)u.Hp / u.MaxHp)?.Name,
                _ => null,
            },
            Chip = c => $"{Who(c.Extra)}{Or(c.Option, "hp").ToUpperInvariant()} {NumberRule.Say(Or(c.Value, "<50%"))}",
            Now = (w, c) => Vital(c, w),
        },
        CardInfo.When(CardType.Effect, "Effect", "A buff or debuff, or one running out", Group) with
        {
            Find = "you target party status food well fed medicine time left expire",
            Reactive = true,
            Start = c => c.Extra = "me",
            Match = (w, c, _) => Eval.Effect(w, c),
            About = (w, c) => c.Extra switch
            {
                "target" => w.People.Find(p => p.IsTarget)?.Key,
                "party" or "party-others" => w.Party.Find(u => Eval.HasEffect(u, c))?.Name,
                _ => null,
            },
            Chip = c => Listed($"{Who(c.Extra)}Effect", c, "name") + (c.Number > 0 ? $", {Timing.Say(c.Number)} Left" : string.Empty),
            Now = (w, c) => (c.Extra switch
            {
                "target" => w.TargetUnit.Effects,
                "party" or "party-others" => w.Party.SelectMany(p => p.Effects).Concat(c.Extra == "party" ? w.Me.Effects : []).Distinct().ToList(),
                _ => w.Me.Effects,
            }) is { Count: > 0 } list ? string.Join(", ", list) : "no effects",
        },
        CardInfo.When(CardType.Enmity, "Enmity", "Enemies targeting you", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Number(w.EnemiesOnMe, Or(v, ">=1")),
            Chip = c => $"Enmity {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => w.EnemiesOnMe == 0 ? "no enemy is targeting you" : $"{w.EnemiesOnMe} targeting you",
        },
        CardInfo.When(CardType.Hurt, "Took Damage", "Your HP just dropped", Group) with
        {
            Find = "player npc hit",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "any"; c.Number = 3; },
            Match = Eval.Hurt,
            Chip = c => "Took Damage" + (c.Option is "player" or "npc" ? $" by {(c.Option == "npc" ? "NPC" : "Player")}" : string.Empty)
                + (Blank(c.Value) ? string.Empty : $" {c.Value.Trim()}+") + $" {Seconds(c, 3)}s",
            Now = (w, _) => w.HurtAgoSec > 600 ? "no damage seen yet"
                : $"last hit {Timing.Say(Math.Floor(w.HurtAgoSec))} ago" + (w.HurtAmount > 0 ? $", {w.HurtAmount} HP" : string.Empty) + (w.HurtByPlayer ? ", by a player" : ", by an NPC"),
        },
        CardInfo.When(CardType.PartyDown, "Party Down", "Party members at 0 HP", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Number(w.PartyDown, Or(v, ">=1")),
            About = (w, _) => w.Party.Find(u => u.Down)?.Name,
            Chip = c => $"Party Down {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => $"{w.PartyDown} down",
        },
        CardInfo.When(CardType.Chat, "Chat Message", "Someone said something in chat", Group) with
        {
            Find = "channels message words",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "tell"; c.Number = 5; c.Permanent = false; },
            Match = Eval.Chat,
            About = (w, c) => Eval.ChatLine(w, c.Option, c.Extra, c.Value.Trim(), c.Number > 0 ? c.Number : 5, c.Permanent) is { Mine: false } line ? line.Sender : null,
            Gap = c => Blank(c.Option) ? "channel" : null,
            Chip = c => $"Chat {Or(c.Option, "any")}" + From(Names(c)) + (Blank(c.Value) ? string.Empty : $" \"{c.Value.Trim()}\""),
            Now = (w, _) => w.LastChat is { } line ? $"last: [{line.Channel}] {line.Sender}: {Clip(line.Text)} ({Timing.Say(Math.Floor(line.AgeSec))} ago)" : "no chat yet",
            Typed = TypedText.Value | TypedText.Names,
        },
        CardInfo.When(CardType.Emote, "Emote", "An emote at you, by you, or nearby", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "on-me"; c.Number = 5; },
            Match = Eval.Emote,
            About = (w, c) => Eval.EmoteLine(w, c, c.Value.Trim()) is { ByMe: false } line ? line.Who : null,
            Chip = c => "Emote " + (c.Option switch { "by-me" => "by You", "near" => "Nearby", _ => "at You" })
                + (Blank(c.Value) ? string.Empty : " " + Names(c, ListField.Value)) + (c.Option == "by-me" ? string.Empty : From(Names(c))),
            Now = (w, _) => w.Emotes.Count == 0 ? (Eval.EmotesWatched() ? "no emotes seen yet" : "emote watching is off")
                : w.Emotes.OrderBy(e => e.AgeSec).First() is var e ? $"last: {(e.ByMe ? "you" : e.Who)} {e.Name}{(e.OnMe && !e.ByMe ? " on you" : string.Empty)} ({Timing.Say(Math.Floor(e.AgeSec))} ago)" : string.Empty,
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.Ability, "Ability or Spell", "One you use, or one used on you", Group) with
        {
            Find = "cast casts casting action skill raise heal buff",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = Abilities.ByMe; c.Number = 5; },
            Match = (w, c, v) => Abilities.Find(w, c, v) is not null,
            About = (w, c) => Abilities.About(Abilities.Find(w, c, c.Value.Trim())),
            Said = (w, c) => Abilities.Find(w, c, c.Value.Trim()) is { } l ? [l.Name, l.ByMe ? l.Target : l.Who] : null,
            Chip = c => (c.Option switch { Abilities.OnMe => "Used on You: ", Abilities.Enemy => "Enemy Uses on You: ", Abilities.Near => "Used Nearby: ", _ => "You Use: " })
                + (Blank(c.Value) ? "Any Ability" : Names(c, ListField.Value)) + (c.Option is Abilities.Enemy or Abilities.ByMe ? string.Empty : From(Names(c))),
            Now = (w, _) => w.Abilities.MinBy(l => l.AgeSec) is { } l ? $"last: {(l.ByMe ? "you" : l.Who)} {l.Name}{(l is { OnMe: true, ByMe: false } ? " on you" : string.Empty)} ({Timing.Say(Math.Floor(l.AgeSec))} ago)"
                : "no abilities seen yet",
            Typed = TypedText.Names,
        },
    ];

    private static string Who(string? who) => who switch
    {
        "target" => "Target's ",
        "party-any" => "A Party Member's ",
        "party-all" => "Everyone's ",
        "party" => "Party's ",
        "party-others" => "A Party Member's ",
        _ => string.Empty,
    };

    private static string Vital(Card card, World w)
    {
        var stat = Or(card.Option, "hp");
        string One(Unit u)
        {
            var (now, max) = u.Stat(stat);
            return max <= 0 ? "-" : $"{now}/{max} ({now * 100 / max}%)";
        }
        return card.Extra switch
        {
            "target" => w.TargetUnit.Present ? $"{w.TargetUnit.Name} {One(w.TargetUnit)}" : "no target",
            "party-any" or "party-all" => w.Party.Count == 0 ? $"solo · you {One(w.Me)}" : $"you {One(w.Me)} · " + string.Join(" · ", w.Party.Select(p => $"{p.Name} {One(p)}")),
            _ => One(w.Me),
        };
    }
}
