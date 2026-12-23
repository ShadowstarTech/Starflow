using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: something that just happened. True for a few seconds, then false again.
internal static class HappenedCards
{
    private const string Group = "Just Happened";

    public static readonly string[] InviteKeys = ["any", "party", "alliance", "fc", "ls", "cwls", "fellowship", "pvpteam", "match", "friend", "trade", "duel", "ready"];
    public static readonly string[] InviteNames = ["Anything", "Party", "Alliance", "Free Company", "Linkshell", "Cross-World LS", "Fellowship", "PvP Team", "Custom Match", "Friend Request", "Trade", "Duel", "Ready Check"];
    public static readonly string[] FriendKeys = ["on", "off"];
    public static readonly string[] FriendNames = ["Logged In", "Logged Out"];
    public static readonly string[] PartyKeys = ["leader", "joined", "left", "disbanded", "someone-joined", "someone-left"];
    public static readonly string[] PartyNames = ["You Became the Leader", "You Joined a Party", "You Left the Party", "The Party Disbanded", "Someone Joined", "Someone Left"];
    public static readonly string[] ArrivedKeys = ["zone", "world", "login"];
    public static readonly string[] ArrivedNames = ["Changed Zone", "Travelled to Another World", "Logged In"];
    public static readonly string[] DutyKeys = ["pop", "started", "completed", "wiped"];
    public static readonly string[] DutyNames = ["Queue Popped", "Duty Started", "Duty Completed", "Party Wiped"];

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Tell, "Tell (DM) Received", "A private message, from anyone or people you pick", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => c.Number = 5,
            Match = (w, c, v) => Eval.ChatLines(w, "tell", c.Extra, v, Seconds(c), false),
            Chip = c => "Tell" + From(c.Extra) + (Blank(c.Value) ? string.Empty : $" \"{c.Value.Trim()}\""),
            Now = (w, _) => w.Chat.Where(l => l.Channel == "tell" && !l.Mine).OrderBy(l => l.AgeSec).FirstOrDefault() is { } line
                ? $"last: {line.Sender}: {Clip(line.Text)} ({line.AgeSec:0} s ago)" : "no tells in the last two minutes",
            Typed = TypedText.Value | TypedText.Names,
        },
        CardInfo.When(CardType.MissedTells, "Missed Tells", "Messages (DM) that came while you were Away or in another window", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Number(w.MissedTells, Or(v, ">=1")),
            Chip = c => $"Missed Tells {Or(c.Value, ">=1")}",
            Now = (w, _) => w.MissedTells == 0 ? "none missed" : $"{w.MissedTells} from {string.Join(", ", w.MissedFrom)}",
        },
        CardInfo.When(CardType.Invited, "Invited or Asked", "Party, alliance, linkshell, or friend invite, trade, duel, ready check", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "party"; c.Number = 10; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Invited, c.Extra),
            Chip = c => $"{(Or(c.Option, "any") == "any" ? "Any Invite" : Name(InviteKeys, InviteNames, c.Option) + (c.Option is "trade" or "duel" or "ready" or "friend" ? string.Empty : " Invite"))}{From(c.Extra)}",
            Now = (w, _) => Last(w, Moments.Invited, m => $"{Name(InviteKeys, InviteNames, m.What)}{From(m.Who)}"),
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.Friend, "Friend Online", "A friend or Free Company member logs in or out", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "on"; c.Number = 10; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Friend, c.Extra),
            Chip = c => $"{(Blank(c.Extra) ? "Friend" : c.Extra.Trim())} {(c.Option == "off" ? "Logged Out" : "Logged In")}",
            Now = (w, _) => Last(w, Moments.Friend, m => $"{m.Who} logged {(m.What == "on" ? "in" : "out")}"),
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.PartyChange, "Party Change", "Made the party leader, joined, left, or disbanded", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "leader"; c.Number = 5; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Party, null),
            Chip = c => Name(PartyKeys, PartyNames, c.Option),
            Now = (w, _) => Last(w, Moments.Party, m => Name(PartyKeys, PartyNames, m.What) + (m.Who.Length > 0 ? $" ({m.Who})" : string.Empty)),
        },
        CardInfo.When(CardType.Arrived, "Just Arrived", "Logged in, changed zone, or world (server) travel", Group) with
        {
            BlankOk = true,
            Start = c => { c.Option = "zone"; c.Number = 5; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Arrived, null),
            Chip = c => Name(ArrivedKeys, ArrivedNames, c.Option),
            Now = (w, _) => Last(w, Moments.Arrived, m => $"{Name(ArrivedKeys, ArrivedNames, m.What)}: {m.Who}"),
        },
        CardInfo.When(CardType.Commended, "Commendation", "You received player commendations, any or a number", Group) with
        {
            BlankOk = true,
            Start = c => { c.Value = ">=1"; c.Number = 10; },
            Match = (w, c, v) => Eval.CommendsWithin(w, Seconds(c, 10)) is > 0 and var got && Match.Number(got, Or(v, ">=1")),
            Chip = c => $"Commendations {Or(c.Value, ">=1")}",
            Now = (w, _) => Last(w, Moments.Commended, m => $"{m.Count} received") + (w.Commends > 0 ? $", {w.Commends} in all" : string.Empty),
        },
        CardInfo.When(CardType.DutyMoment, "Duty Moment", "The queue pops, or a duty starts, completes, or wipes", Group) with
        {
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "pop"; c.Number = 10; },
            Match = (w, c, v) => Eval.Happened(w, c, Moments.Duty, null, v),
            Chip = c => Name(DutyKeys, DutyNames, c.Option) + (Blank(c.Value) ? string.Empty : $" {c.Value.Trim()}"),
            Now = (w, _) => Last(w, Moments.Duty, m => $"{Name(DutyKeys, DutyNames, m.What)}: {m.Who}"),
        },
    ];

    internal static string Name(string[] keys, string[] names, string? key) =>
        System.Array.FindIndex(keys, k => k.Equals((key ?? string.Empty).Trim(), System.StringComparison.OrdinalIgnoreCase)) is >= 0 and var i ? names[i] : names[0];

    private static string Last(World w, string kind, System.Func<Moment, string> words) =>
        w.Last(kind) is { } moment ? $"last: {words(moment)} ({moment.AgeSec:0} s ago)" : "nothing yet";
}
