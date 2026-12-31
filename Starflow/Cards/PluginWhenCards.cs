using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: what other plugins are and say. The answers come through the hooks on Eval.
internal static class PluginWhenCards
{
    private const string Group = "Plugins";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Plugin, "Plugin State", "On, off, installed, or out of date", Group) with
        {
            Find = "not installed testing dev",
            Match = (_, c, v) => Blank(c.Option) ? Eval.PluginLoaded(v) : v.Length > 0 && PluginStates.Matches(Eval.PluginFind(v), c.Option),
            Gap = c => NeedsValue(c, "plugin name"),
            Chip = c => $"Plugin {Or(c.Value, "name")} {PluginStates.Short(c.Option)}",
        },
        CardInfo.When(CardType.PluginRead, "Plugin Status", "What a plugin reports, such as busy", Group) with
        {
            Find = "enabled number says changed different",
            Match = Answers,
            Said = Answer,
            Gap = c => NeedsValue(c, "plugin function"),
            Chip = c => $"{Share(c.Value, "Plugin Status")}{Args(c.Extra)}{(Blank(c.Part) ? string.Empty : " " + c.Part!.Split('/')[^1])} {Want(c)}",
            Needs = c => IpcNames.Prefix(c.Value),
            Typed = TypedText.Option | TypedText.Extra,
        },
        CardInfo.When(CardType.PluginSetting, "Plugin Setting", "A value in a plugin's settings", Group) with
        {
            Find = "saved on off changed different",
            Match = Answers,
            Said = Answer,
            Gap = c => Blank(c.Value) ? "plugin name" : Blank(c.Extra) ? "setting" : null,
            Chip = c => $"{Or(c.Value, "Plugin")} {Or(Or(c.Extra, "setting").Split('/')[^1], "setting")} {Want(c)}",
            Needs = c => c.Value,
            // Some plugins keep settings under a character's name.
            Yours = c => c.Extra.Contains('@') || PublishForm.LooksLikeName(c.Extra) ? "setting" : null,
            Typed = TypedText.Option,
        },
        CardInfo.When(CardType.PluginLive, "Live Value", "A value inside a running plugin", Group) with
        {
            Find = "memory inside hidden shares nothing changed different state",
            // It can hold anything, a fight included.
            Reactive = true,
            Match = Answers,
            Said = Answer,
            Gap = c => Blank(c.Value) ? "plugin name" : Blank(c.Extra) ? "value" : null,
            Chip = c => $"{Or(c.Value, "Plugin")} {Or(Or(c.Extra, "value").Split('/', ':')[^1], "value")} {Want(c)}",
            Needs = c => c.Value,
            Typed = TypedText.Option,
        },
        CardInfo.When(CardType.PluginEvent, "Plugin Event", "A plugin just announced something", Group) with
        {
            Find = "happened announced fired watch",
            Start = c => c.Number = 5,
            Match = (_, c, v) => Heard(c, v) is not null,
            About = (_, c) => Heard(c, c.Value) is { } heard ? Subject.NameIn(heard.Pieces) : null,
            Said = (_, c) => Heard(c, c.Value)?.Pieces,
            Gap = c => NeedsValue(c, "plugin event"),
            Chip = c => (EventNames.Named(c.Value) ?? Share(c.Value, "Plugin Event")) + (Blank(c.Option) ? string.Empty : $" {c.Option.Trim()}") + (Pieces(c) is { Length: > 0 } p ? $" ({p})" : string.Empty) + $" {Seconds(c)}s",
            Needs = c => EventNames.Find(c.Value)?.Plugin ?? IpcNames.Prefix(c.Value),
            Typed = TypedText.Option | TypedText.Extra,
        },
        CardInfo.When(CardType.InfoBar, "Info Bar Text", "What a plugin shows in the server info bar", Group) with
        {
            Find = "dtr top right clock entry says",
            Match = (_, c, v) => Eval.InfoBarText(v) is { } text && (c.Detail == Changed ? Changing(c, text) : Blank(c.Option) || PluginValue.Matches(text, c.Option)),
            Said = (_, c) => Eval.InfoBarText(c.Value.Trim()) is { } text ? [text] : null,
            Gap = c => NeedsValue(c, "info bar entry"),
            Chip = c => $"Info Bar {Or(c.Value, "entry")} {(c.Detail == Changed ? Want(c) : Or(c.Option, "showing"))}",
            Now = (_, c) => Blank(c.Value) ? string.Empty : Eval.InfoBarText(c.Value.Trim()) is { } text ? $"it says \"{Clip(text)}\"" : "it isn't showing",
            Typed = TypedText.Option,
        },
        CardInfo.When(CardType.PluginWindow, "Plugin Window", "A plugin's window is open", Group) with
        {
            Find = "open closed panel menu imgui",
            Match = (_, _, v) => PluginWindowNames.Open(Eval.PluginWindows(), v),
            Gap = c => NeedsValue(c, "window"),
            Chip = c => $"Window {Or(string.Join(" or ", Eval.Words(c.Value).Select(PluginWindowNames.Shown)), "name")}",
        },
    ];

    // In Detail: true for a while after the answer is a new one, not while it is a certain one.
    public const string Changed = "changed";

    private static bool Answers(World world, Card card, string value) =>
        Eval.PluginAnswer(card) is { } answer && (card.Detail == Changed ? Changing(card, answer) : PluginValue.Matches(answer, card.Option));

    private static bool Changing(Card card, string answer) =>
        Eval.AnswerChanged(card, answer) is { } ago && ago <= Seconds(card) && (Blank(card.Option) || PluginValue.Matches(answer, card.Option));

    private static string[]? Answer(World world, Card card) => Eval.PluginAnswer(card) is { } answer ? [answer] : null;

    private static string Want(Card card) => card.Detail == Changed ? "changed" + (Blank(card.Option) ? string.Empty : $" to {card.Option.Trim()}") : Or(card.Option, "on");

    // Option looks in all of it. Extra has one line for each piece, and a blank line takes anything.
    internal static PluginHeard? Heard(Card card, string value)
    {
        if (Eval.PluginEvent(value) is not { } heard || heard.AgeSec > Seconds(card)) return null;
        if (!Blank(card.Option) && !PluginValue.Matches(heard.Text, card.Option)) return null;
        var want = (card.Extra ?? string.Empty).Split('\n');
        for (var i = 0; i < want.Length; i++)
        {
            if (!Blank(want[i]) && (i >= heard.Pieces.Length || !PluginValue.Matches(heard.Pieces[i], want[i]))) return null;
        }
        return heard;
    }

    private static string Pieces(Card card) => string.Join(", ", (card.Extra ?? string.Empty).Split('\n').Select((want, i) => (want, i)).Where(p => !Blank(p.want))
        .Select(p => $"{EventNames.Piece(card.Value, p.i)} {p.want.Trim()}"));
}
