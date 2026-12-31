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
        CardInfo.Do(CardType.Journal, "Write in Journal", "A dated line you can read later", Group) with
        {
            Find = "log note diary record history file save text",
            Random = _ => true,
            Chip = c => $"Journal: {Or(c.Value, "text")}",
            Typed = TypedText.Value | TypedText.Option,
        },
        CardInfo.Do(CardType.CopyText, "Copy Text", "Puts text on your clipboard", Group) with
        {
            Find = "clipboard paste name",
            NoCharacter = _ => true,
            Random = _ => true,
            Chip = c => $"Copy {Or(c.Value, "text")}",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.OpenLink, "Open a Link", "Asks first, then opens your browser", Group) with
        {
            Find = "url website web page browser youtube spotify song video tell",
            NoCharacter = c => c.Option == Links.Mine,
            Start = c => c.Option = Links.Tell,
            Gap = c => c.Option == Links.Mine ? NeedsValue(c, "web address") : null,
            Chip = c => c.Option == Links.Mine ? $"Offer to Open {Or(c.Value, "a link")}" : c.Option == Links.AnyChat ? "Offer to Open a Link from Chat" : "Offer to Open a Link from a Tell",
            Typed = TypedText.Value | TypedText.Extra,
        },
        CardInfo.Do(CardType.Notice, "Chat Notice", "Text in your chat log, only for you", Group) with
        {
            Find = "print notify message random",
            Random = _ => true,
            Chip = c => Blank(c.Value) ? "Chat Notice" : $"Notice {c.Value.Trim()}",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Toast, "Toast", "A short message over the game", Group) with
        {
            NoCharacter = c => c.Option == "corner",
            Find = "pop-up corner notification random",
            Random = _ => true,
            Start = c => c.Option = "normal",
            Gap = c => NeedsValue(c, "text to show"),
            Chip = c => $"Toast \"{Or(c.Value, "text")}\"",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Banner, "Banner", "Big text across the screen", Group) with
        {
            NoCharacter = _ => true,
            Find = "full screen notification seconds random",
            Random = _ => true,
            Start = c => { c.Option = "gold"; c.Number = 4; },
            Gap = c => NeedsValue(c, "text to show"),
            Chip = c => $"Banner \"{Or(c.Value, "text")}\"",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Flash, "Flash the Taskbar", "When you're in another window", Group) with
        {
            NoCharacter = _ => true,
            Find = "alert behind",
            Chip = _ => "Flash the Taskbar",
        },
        CardInfo.Do(CardType.Sound, "Sound", "A game sound or your own file", Group) with
        {
            NoCharacter = _ => true,
            Find = "effect play se chat ui menu wav mp3 music volume stop random",
            Random = c => Sounds.Kind(c) != Sounds.Stop,
            Start = c => c.Number = 1,
            Gap = Sounds.Gap,
            Chip = Sounds.Chip,
            Yours = c => Sounds.HasPath(c) ? "sound file" : null,
        },
        CardInfo.Do(CardType.Speak, "Say Out Loud", "Reads text aloud, only for you", Group) with
        {
            NoCharacter = _ => true,
            Find = "speech voice spoken tokens tts random",
            Random = _ => true,
            Start = c => { c.Value = "{chatsender} sent you a tell"; c.Number = 100; },
            Gap = c => NeedsValue(c, "text to say"),
            Chip = c => $"Say \"{Or(c.Value, "text")}\"{(c.Option == Voices.Edge ? " with EdgeTTS" : string.Empty)}",
            Typed = TypedText.Value,
        },
        CardInfo.Do(CardType.Webhook, "Webhook", "Send to Discord or any URL", Group) with
        {
            NoCharacter = _ => true,
            Find = "post",
            Start = c => { c.Option = "application/json"; c.Extra = WebhookText.DiscordTemplate; },
            Gap = c => WebhookText.ValidUrl(c.Value, out _) ? null : "webhook URL",
            Chip = c => "Webhook " + WebhookText.Host(c.Value),
            Yours = c => Blank(c.Value) && Blank(c.Extra) ? null : "webhook link",
        },
    ];
}
