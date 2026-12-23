using static Starflow.CardTable;

namespace Starflow;

// Do: things that get your attention, or someone else's.
internal static class AlertCards
{
    private const string Group = "Alerts";

    public static readonly string[] NoticeKeys = ["", "echo", "system", "notice", "urgent", "error"];
    public static readonly string[] NoticeNames = ["Usual", "Echo", "System", "Notice", "Urgent", "Error (Red)"];
    public static readonly string[] ToastKeys = ["normal", "quest", "error", "corner"];
    public static readonly string[] ToastNames = ["Across the Middle", "Quest Style, with a Check Mark", "Error Style (Red)", "Pop-Up in the Corner"];
    public static readonly string[] BannerKeys = ["gold", "white", "teal", "red", "violet"];
    public static readonly string[] BannerNames = ["Gold", "White", "Teal", "Red", "Violet"];

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Notice, "Chat Notice", "Print text in your chat log, only you see it", Group) with
        {
            Chip = c => Blank(c.Value) ? "Chat Notice" : $"Notice {c.Value.Trim()}",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Toast, "Toast", "A short message over the game, or a pop-up in the corner", Group) with
        {
            Start = c => c.Option = "normal",
            Gap = c => NeedsValue(c, "text to show"),
            Chip = c => $"Toast \"{Or(c.Value, "text")}\"",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Banner, "Banner", "Big text across the screen for a few seconds", Group) with
        {
            Start = c => { c.Option = "gold"; c.Number = 4; },
            Gap = c => NeedsValue(c, "text to show"),
            Chip = c => $"Banner \"{Or(c.Value, "text")}\"",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Flash, "Flash the Taskbar", "When the game is behind another window", Group) with
        {
            Chip = _ => "Flash the Taskbar",
        },
        CardInfo.Do(CardType.Sound, "Sound", "A chat sound effect only you hear", Group) with
        {
            Start = c => c.Number = 1,
            Gap = c => c.Number is < 1 or > 16 ? "sound from 1 to 16" : null,
            Chip = c => $"Sound <se.{c.Number}>",
        },
        CardInfo.Do(CardType.Speak, "Say Out Loud", "Spoken text only you hear, with tokens", Group) with
        {
            Start = c => { c.Value = "{chatsender} sent you a tell"; c.Number = 100; },
            Gap = c => NeedsValue(c, "text to say"),
            Chip = c => $"Say \"{Or(c.Value, "text")}\"",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Webhook, "Webhook", "POST to Discord or any URL", Group) with
        {
            Start = c => { c.Option = "application/json"; c.Extra = WebhookText.DiscordTemplate; },
            Gap = c => WebhookText.ValidUrl(c.Value, out _) ? null : "webhook URL",
            Chip = c => "Webhook " + WebhookText.Host(c.Value),
            Yours = c => Blank(c.Value) && Blank(c.Extra) ? null : "webhook link",
        },
    ];
}
