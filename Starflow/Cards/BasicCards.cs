using System;
using static Starflow.CardTable;

namespace Starflow;

// Do: commands, waits, and the game's own settings.
internal static class BasicCards
{
    private const string Group = "Basics";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Command, "Command or Macro", "Repeats up to 30 times", Group) with
        {
            Start = c => { c.Repeat = 1; c.WaitMs = 400; },
            Gap = c => Blank(c.Value) ? "command" : Tokens.HeadIsToken(c.Value) ? "command word that is not a token" : null,
            Chip = c => Or(c.Value, "/command") + (Math.Clamp(c.Repeat, 1, 30) is > 1 and var times ? $" ×{times}" : string.Empty),
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Wait, "Wait", "Delay before the next card", Group) with
        {
            Start = c => c.WaitMs = 500,
            Chip = c => c.WaitMs <= 0 ? "Wait" : $"Wait {c.WaitMs} ms",
        },
        CardInfo.Do(CardType.Answer, "Answer or Refuse", "Accept or decline a party invite, ready check, refuse duels", Group) with
        {
            Start = c => c.Option = Answers.Decline,
            Chip = c => Answers.Name(c.Option) + (Answers.TakesNames(c.Option) ? From(c.Extra) : string.Empty),
            Typed = TypedText.Names,
        },
        CardInfo.Do(CardType.Setting, "Game Setting", "A system or UI option", Group) with
        {
            Start = c => { c.Option = "System"; c.Value = "SoundMaster"; c.Extra = "100"; },
            Gap = c => Blank(c.Value) ? "option" : OptionGuide.Blocked(c.Value) ? "option Starflow is allowed to write" : null,
            Chip = c => $"{Or(c.Value, "option")} = {Or(c.Extra, "?")}",
            Slotted = _ => true,
            Yours = c => Blank(c.Extra) || PublishForm.IsSettingValue(c.Extra) ? null : "value",
        },
    ];
}
