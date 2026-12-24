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
            Find = "enabled number says",
            Match = Answers,
            Gap = c => NeedsValue(c, "plugin function"),
            Chip = c => $"{Share(c.Value, "Plugin Status")}{Args(c.Extra)} {Or(c.Option, "on")}",
            Needs = c => IpcNames.Prefix(c.Value),
            Typed = TypedText.Option | TypedText.Extra,
        },
        CardInfo.When(CardType.PluginSetting, "Plugin Setting", "A value in a plugin's settings", Group) with
        {
            Find = "saved on off",
            Match = Answers,
            Gap = c => Blank(c.Value) ? "plugin name" : Blank(c.Extra) ? "setting" : null,
            Chip = c => $"{Or(c.Value, "Plugin")} {Or(Or(c.Extra, "setting").Split('/')[^1], "setting")} {Or(c.Option, "on")}",
            Needs = c => c.Value,
            // Some plugins keep settings under a character's name.
            Yours = c => c.Extra.Contains('@') || PublishForm.LooksLikeName(c.Extra) ? "setting" : null,
            Typed = TypedText.Option,
        },
        CardInfo.When(CardType.PluginEvent, "Plugin Event", "A plugin just announced something", Group) with
        {
            Start = c => c.Number = 5,
            Match = (_, c, v) => Eval.PluginEvent(v) is { } heard && heard.AgeSec <= Seconds(c) && (Blank(c.Option) || PluginValue.Matches(heard.Text, c.Option)),
            Gap = c => NeedsValue(c, "plugin event"),
            Chip = c => Share(c.Value, "Plugin Event") + (Blank(c.Option) ? string.Empty : $" {c.Option.Trim()}") + $" {Seconds(c)}s",
            Needs = c => IpcNames.Prefix(c.Value),
            Typed = TypedText.Option,
        },
    ];

    private static bool Answers(World world, Card card, string value) =>
        Eval.PluginAnswer(card) is { } answer && PluginValue.Matches(answer, card.Option);
}
