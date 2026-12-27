using System;
using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: something that just happened. True for a few seconds, then false again.
internal static class HappenedCards
{
    private const string Group = "When Something Happens";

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

    public static readonly string[] ScreenKeys = ["any", "normal", "quest", "error"];
    public static readonly string[] ScreenNames = ["Any of These", "Middle of the Screen", "Quest Style", "Red Error Text"];
    public static readonly string[] LookKeys = ["any", "design", "revert", "gear"];
    public static readonly string[] LookNames = ["Any of These", "A Design Went On", "Back to Your Own Look", "Your Gear Set Changed"];

    // The newest one that fits. A ticked item goes by its number, and a typed word by its name.
    private static Moment? Got(World w, Card c, string value) => w.Happened.Where(m => m.Kind == Moments.Item && m.AgeSec <= Seconds(c)
        && (value.Length == 0 || (Starflow.Match.IsRegex(value, out _) ? Starflow.Match.AnyTerm(m.Who, value)
            : ValueList.Parts(value).Any(p => p.TrimStart('=') is var part && (part == m.What || (!part.All(char.IsDigit) && m.Who.Contains(part, StringComparison.OrdinalIgnoreCase)))))))
        .MinBy(m => m.AgeSec);

    private static Moment? Leveled(World w, Card c, string value) => w.Happened.Where(m => m.Kind == Moments.Level && m.AgeSec <= Seconds(c)
        && (value.Length == 0 || Starflow.Match.Number(m.Count, value))).MinBy(m => m.AgeSec);

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Tell, "Tell (DM) Received", "Someone sent you a private message", Group) with
        {
            Find = "dm whisper anyone",
            Reactive = true,
            BlankOk = true,
            Start = c => c.Number = 5,
            Match = (w, c, v) => Eval.ChatLine(w, "tell", c.Extra, v, Seconds(c), false) is not null,
            About = (w, c) => Eval.ChatLine(w, "tell", c.Extra, c.Value.Trim(), Seconds(c), false)?.Sender,
            Chip = c => "Tell" + From(Names(c)) + (Blank(c.Value) ? string.Empty : $" \"{c.Value.Trim()}\""),
            Now = (w, _) => w.Chat.Where(l => l.Channel == "tell" && !l.Mine).OrderBy(l => l.AgeSec).FirstOrDefault() is { } line
                ? $"last: {line.Sender}: {Clip(line.Text)} ({Timing.Say(Math.Floor(line.AgeSec))} ago)" : "no tells in the last two minutes",
            Typed = TypedText.Value | TypedText.Names,
        },
        CardInfo.When(CardType.MissedTells, "Missed Tells", "Tells that came while you were away", Group) with
        {
            Find = "messages dm private window",
            Reactive = true,
            BlankOk = true,
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Number(w.MissedTells, Or(v, ">=1")),
            Chip = c => $"Missed Tells {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => w.MissedTells == 0 ? "none missed" : $"{w.MissedTells} from {string.Join(", ", w.MissedFrom)}",
        },
        CardInfo.When(CardType.Invited, "Invited or Asked", "An invite, trade, duel, or ready check", Group) with
        {
            Find = "party alliance linkshell friend request",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "party"; c.Number = 10; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Invited, c.Extra),
            About = (w, c) => Eval.Moment(w, c, Moments.Invited, c.Extra)?.Who,
            Chip = c => $"{(Or(c.Option, "any") == "any" ? "Any Invite" : Name(InviteKeys, InviteNames, c.Option) + (c.Option is "trade" or "duel" or "ready" or "friend" ? string.Empty : " Invite"))}{From(Names(c))}",
            Now = (w, _) => Last(w, Moments.Invited, m => $"{Name(InviteKeys, InviteNames, m.What)}{From(m.Who)}"),
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.Friend, "Friend Online", "A friend or FC member logs in or out", Group) with
        {
            Find = "free company offline",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "on"; c.Number = 10; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Friend, c.Extra),
            About = (w, c) => Eval.Moment(w, c, Moments.Friend, c.Extra)?.Who,
            Chip = c => $"{Or(Names(c), "Friend")} {(c.Option == "off" ? "Logged Out" : "Logged In")}",
            Now = (w, _) => Last(w, Moments.Friend, m => $"{m.Who} logged {(m.What == "on" ? "in" : "out")}"),
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.HealthChange, "Health Change", "Someone goes down, is raised, or is hit", Group) with
        {
            Find = "hp die died dies dead death ko raise resurrect party member player damage",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "down|party-others"; c.Number = 5; },
            Match = (w, c, _) => HealthWatch.Newest(w, c) is not null,
            About = (w, c) => HealthWatch.Newest(w, c)?.Who,
            Chip = HealthWatch.Chip,
            Now = (w, _) => w.Health.MinBy(l => l.AgeSec) is { } l ? $"last: {HealthWatch.Line(l)} ({Timing.Say(Math.Floor(l.AgeSec))} ago)" : "nothing in the last two minutes",
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.PairAsk, "Pair Request", "Someone asks to pair in a sync plugin", Group) with
        {
            Find = "lightless playersync mare sync syncing invite",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "any"; c.Number = 10; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Sync, c.Extra),
            About = (w, c) => Eval.Moment(w, c, Moments.Sync, c.Extra)?.Who,
            Chip = c => $"Pair Request{(Or(c.Option, "any") == "any" ? string.Empty : ", " + Name(SyncAsks.PluginKeys, SyncAsks.PluginNames, c.Option))}{From(Names(c))}",
            Now = (w, _) => Last(w, Moments.Sync, m => $"{Name(SyncAsks.PluginKeys, SyncAsks.PluginNames, m.What)}{From(m.Who)}"),
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.LookChange, "Look Change", "A design went on, or came off", Group) with
        {
            Find = "glamourer outfit glamour gear set revert appearance",
            Reactive = true,
            Start = c => { c.Option = "design"; c.Number = 5; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Look, null),
            Chip = c => $"Look: {Name(LookKeys, LookNames, c.Option)}",
            Now = (w, _) => Last(w, Moments.Look, m => Name(LookKeys, LookNames, m.What).ToLowerInvariant()),
            Needs = _ => "Glamourer",
        },
        CardInfo.When(CardType.GotItem, "Got an Item", "Something went into your bags", Group) with
        {
            Find = "received loot obtained drop gathered fish caught crafted reward",
            BlankOk = true,
            Start = c => c.Number = 5,
            Match = (w, c, v) => Got(w, c, v) is not null,
            Said = (w, c) => Got(w, c, c.Value.Trim()) is { } m ? [m.Who, m.Count.ToString()] : null,
            Chip = c => Blank(c.Value) ? "Got an Item" : $"Got {(SavedLists.NameOf(c) is { Length: > 0 } list ? list : ValueList.Say(c.Value, false, Eval.ItemLabel))}",
            Now = (w, _) => Last(w, Moments.Item, m => $"{m.Count} {m.Who}"),
        },
        CardInfo.When(CardType.LevelUp, "Level Up", "One of your jobs reached a new level", Group) with
        {
            Find = "leveled job ding reached",
            BlankOk = true,
            Start = c => c.Number = 10,
            Match = (w, c, v) => Leveled(w, c, v) is not null,
            Said = (w, c) => Leveled(w, c, c.Value.Trim()) is { } m ? [m.Who, m.Count.ToString()] : null,
            Chip = c => "Level Up" + (Blank(c.Value) ? string.Empty : $" {NumberRule.Say(c.Value)}"),
            Now = (w, _) => Last(w, Moments.Level, m => $"{m.Who} {m.Count}"),
        },
        CardInfo.When(CardType.OnScreen, "On-Screen Message", "The game shows a message on screen", Group) with
        {
            Find = "toast popup text error quest banner",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "any"; c.Number = 5; },
            Match = (w, c, v) => OnScreen(w, c, v) is not null,
            Said = (w, c) => OnScreen(w, c, c.Value.Trim()) is { } m ? [m.Who] : null,
            Chip = c => $"On Screen{(Blank(c.Value) ? string.Empty : $" \"{Clip(c.Value.Trim())}\"")}: {Name(ScreenKeys, ScreenNames, c.Option)}",
            Now = (w, _) => Last(w, Moments.Screen, m => $"\"{Clip(m.Who)}\""),
            Typed = TypedText.Value,
        },
        CardInfo.When(CardType.MoodleMoment, "Moodle Change", "One went on, came off, or ran out", Group) with
        {
            Find = "moodles happened stacks timer ended expired applied removed",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = MoodleChanges.On; c.Number = 5; },
            Match = (w, c, v) => MoodleMoment(w, c, v) is not null,
            About = null,
            Chip = c => $"Moodle {Or(c.Value, "any")}: {Name(MoodleChanges.Keys, MoodleChanges.Names, c.Option)}",
            Now = (w, _) => Last(w, Moments.Moodle, m => $"{m.Who}, {Name(MoodleChanges.Keys, MoodleChanges.Names, m.What).ToLowerInvariant()}"),
            Needs = _ => "Moodles",
            Yours = c => Blank(c.Value) || PublishForm.IsOnlyTokens(c.Value) ? null : "Moodle",
        },
        CardInfo.When(CardType.PartyChange, "Party Change", "Someone joined or left, or you lead now", Group) with
        {
            Find = "leader made disbanded",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "leader"; c.Number = 5; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Party, null),
            About = (w, c) => Eval.Moment(w, c, Moments.Party, null)?.Who,
            Chip = c => Name(PartyKeys, PartyNames, c.Option),
            Now = (w, _) => Last(w, Moments.Party, m => Name(PartyKeys, PartyNames, m.What) + (m.Who.Length > 0 ? $" ({m.Who})" : string.Empty)),
        },
        CardInfo.When(CardType.Arrived, "Just Arrived", "Logged in, or changed zone or world", Group) with
        {
            Find = "world server travel login teleport",
            BlankOk = true,
            Start = c => { c.Option = "zone"; c.Number = 5; },
            Match = (w, c, _) => Eval.Happened(w, c, Moments.Arrived, null),
            Chip = c => Name(ArrivedKeys, ArrivedNames, c.Option),
            Now = (w, _) => Last(w, Moments.Arrived, m => $"{Name(ArrivedKeys, ArrivedNames, m.What)}: {m.Who}"),
        },
        CardInfo.When(CardType.Commended, "Commendation", "You received commendations", Group) with
        {
            Find = "player any number",
            BlankOk = true,
            Start = c => { c.Value = ">=1"; c.Number = 10; },
            Match = (w, c, v) => Eval.CommendsWithin(w, Seconds(c, 10)) is > 0 and var got && Match.Number(got, Or(v, ">=1")),
            Chip = c => $"Commendations {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => Last(w, Moments.Commended, m => $"{m.Count} received") + (w.Commends > 0 ? $", {w.Commends} in all" : string.Empty),
        },
        CardInfo.When(CardType.DutyMoment, "Duty Moment", "Queue pop, start, finish, or wipe", Group) with
        {
            Find = "duty completes",
            Reactive = true,
            BlankOk = true,
            Start = c => { c.Option = "pop"; c.Number = 10; },
            Match = (w, c, v) => Eval.Happened(w, c, Moments.Duty, null, v),
            Chip = c => Name(DutyKeys, DutyNames, c.Option) + (Blank(c.Value) ? string.Empty : $" {ValueList.Say(c.Value, name: Eval.DutyLabel)}"),
            Now = (w, _) => Last(w, Moments.Duty, m => $"{Name(DutyKeys, DutyNames, m.What)}: {m.Who}"),
        },
    ];

    internal static string Name(string[] keys, string[] names, string? key) =>
        System.Array.FindIndex(keys, k => k.Equals((key ?? string.Empty).Trim(), System.StringComparison.OrdinalIgnoreCase)) is >= 0 and var i ? names[i] : names[0];

    private static Moment? MoodleMoment(World w, Card c, string title) => w.Happened.Where(m => m.Kind == Moments.Moodle && m.AgeSec <= Seconds(c)
        && (Blank(c.Option) || c.Option is "any" || c.Option == m.What) && (title.Trim().Length == 0 || Match.AnyOf(m.Who, title))).MinBy(m => m.AgeSec);

    private static Moment? OnScreen(World w, Card c, string words) => w.Happened.Where(m => m.Kind == Moments.Screen && m.AgeSec <= Seconds(c)
        && (Blank(c.Option) || c.Option is "any" || c.Option == m.What) && (words.Length == 0 || Match.AnyTerm(m.Who, words))).MinBy(m => m.AgeSec);

    private static string Last(World w, string kind, System.Func<Moment, string> words) =>
        w.Last(kind) is { } moment ? $"last: {words(moment)} ({Timing.Say(Math.Floor(moment.AgeSec))} ago)" : "nothing yet";
}
