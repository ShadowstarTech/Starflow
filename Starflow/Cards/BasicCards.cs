using System;
using static Starflow.CardTable;

namespace Starflow;

// Do: commands, waits, and the game's own settings.
internal static class BasicCards
{
    // A short breath after a command, so the game takes the next one.
    public const int UsualGapMs = 400;
    private const string Group = "Basics";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Command, "Command or Macro", "Any slash command, once or repeated", Group) with
        {
            Find = "repeat times emote macro gearset random",
            Random = _ => true,
            Lasts = true,
            Start = c => { c.Repeat = 1; c.WaitMs = UsualGapMs; },
            Gap = c => Blank(c.Value) ? "command" : Tokens.HeadIsToken(c.Value) ? "command word that is not a token" : null,
            Chip = c => Or(c.Value, "/command") + (Math.Clamp(c.Repeat, 1, 30) is > 1 and var times ? $" ×{times}" : string.Empty),
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Wait, "Wait", "Seconds before the next card", Group) with
        {
            Find = "delay pause time random",
            Start = c => c.WaitMs = 500,
            Chip = c => c.WaitMs <= 0 && !Timing.Varies(c) ? "Wait" : "Wait " + Timing.SayWait(c),
        },
        CardInfo.Do(CardType.WaitUntil, "Wait Until", "Until combat ends, you land, and more", Group) with
        {
            Find = "delay pause state after combat loading then",
            NoCharacter = _ => true,
            Start = c => { c.Value = "InCombat"; c.Not = true; c.WaitMs = WaitUntil.Usual; },
            Gap = c => NeedsValue(c, "state"),
            Chip = c => "Wait Until " + (Blank(c.Value) ? "?" : (c.Not ? "Not " : string.Empty) + ValueList.Say(c.Value, c.All, StateTable.Label)),
        },
        CardInfo.Do(CardType.SaveValue, "Set Value", "Remember something to use later", Group) with
        {
            Find = "text count plugin variable",
            Start = c => c.Flag = false,
            Gap = c => SavedValues.Clean(c.Option).Length == 0 ? "name" : SavedValues.How(c) switch
            {
                SaveHow.Text when Blank(c.Value) => "value",
                SaveHow.Ask when Blank(c.Value) => "plugin function",
                SaveHow.Setting when Blank(c.Value) => "plugin name",
                SaveHow.Setting when Blank(c.Extra) => "setting",
                _ => null,
            },
            Chip = c => SavedValues.How(c) switch
            {
                SaveHow.Add => $"Add {Or(c.Value, "1")} to {Named(c)}",
                SaveHow.Ask => $"Save {Named(c)} from {Share(c.Value, "a plugin")}",
                SaveHow.Setting => $"Save {Named(c)} from {Or(c.Value, "a plugin")}",
                SaveHow.Clear => $"Clear {Named(c)}",
                _ => $"Save {Named(c)} = {Or(c.Value, "value")}",
            },
            Needs = c => SavedValues.How(c) switch { SaveHow.Ask => IpcNames.Prefix(c.Value), SaveHow.Setting => c.Value, _ => null },
            Yours = c => SavedValues.How(c) == SaveHow.Setting && (c.Extra.Contains('@') || PublishForm.LooksLikeName(c.Extra)) ? "setting" : null,
            Typed = TypedText.Value | TypedText.Option | TypedText.Extra,
        },
        CardInfo.Do(CardType.Answer, "Answer or Refuse", "Party invites, ready checks, duels", Group) with
        {
            Find = "accept decline refuse",
            Start = c => c.Option = Answers.Decline,
            Chip = c => Answers.Name(c.Option) + (Answers.TakesNames(c.Option) ? From(Names(c)) : string.Empty),
            Typed = TypedText.Names,
        },
        CardInfo.Do(CardType.PairAnswer, "Answer a Pair Request", "Accept or dismiss it in a sync plugin", Group) with
        {
            Find = "lightless playersync mare sync syncing accept decline",
            Start = c => { c.Option = SyncAsks.Accept; c.Value = "any"; c.Detail = SyncAsks.Friends; },
            Gap = c => c.Detail == SyncAsks.Names && Blank(c.Extra) ? "name, or a different From" : null,
            Chip = c => $"{HappenedCards.Name(SyncAsks.Keys, SyncAsks.KeyNames, c.Option)} Pair Request from {(c.Detail == SyncAsks.Names ? Or(Names(c), "nobody") : HappenedCards.Name(SyncAsks.WhoKeys, SyncAsks.WhoNames, c.Detail))}",
            Typed = TypedText.Names,
        },
        CardInfo.Do(CardType.Setting, "Game Setting", "Change a system or UI option", Group) with
        {
            NoCharacter = _ => true,
            Find = "graphics sound volume",
            Start = c => { c.Option = "System"; c.Value = "SoundMaster"; c.Extra = "100"; },
            Gap = c => Blank(c.Value) ? "option" : OptionGuide.Blocked(c.Value) ? "option Starflow is allowed to write" : null,
            Chip = c => $"{Or(c.Value, "option")} = {Or(c.Extra, "?")}",
            Slotted = _ => true,
            Yours = c => Blank(c.Extra) || PublishForm.IsSettingValue(c.Extra) ? null : "value",
        },
        CardInfo.Do(CardType.HudLayout, "HUD Layout", "Switch to one of your four layouts", Group) with
        {
            Find = "interface screen hotbars",
            Start = c => c.Number = 1,
            Chip = c => HudLayouts.Names[HudLayouts.Of(c) - 1],
            Slotted = _ => true,
            BlankOk = true,
        },
    ];

    private static string Named(Card c) => Or(SavedValues.Clean(c.Option), "a value");
}
