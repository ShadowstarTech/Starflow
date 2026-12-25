using static Starflow.CardTable;

namespace Starflow;

// Do: what other players see next to your name.
internal static class StatusCards
{
    private const string Group = "Status";

    public static readonly CardInfo[] All =
    [
        CardInfo.Do(CardType.Online, "Online Status", "Away, busy, role-playing", Group) with
        {
            Start = c => c.Value = "online",
            Chip = c => $"Status {StatusName(c.Value)}",
            Slotted = _ => true,
        },
        CardInfo.Do(CardType.SearchComment, "Search Comment", "Your search info comment", Group) with
        {
            Lasts = true,
            Start = c => c.Back = true,
            CanGoBack = _ => true,
            Slotted = c => c.Back,
            OnceToo = _ => true,
            Find = "random",
            Random = _ => true,
            Gap = c => NeedsValue(c, "comment"),
            Chip = c => $"Comment {Or(c.Value, "text")}",
            Typed = TypedText.Value,
        },
        // Extra keeps the other choices on the form.
        CardInfo.Do(CardType.PartyFinder, "Party Finder Text", "Fills in your recruitment comment", Group) with
        {
            Lasts = true,
            Find = "pf listing recruit random",
            Random = _ => true,
            Gap = c => NeedsValue(c, "comment"),
            Chip = c => $"Party Finder Text {Or(c.Value, "text")}",
            Typed = TypedText.Value,
        },
    ];

    private static string StatusName(string? value) => Or(value, "online").ToLowerInvariant() switch
    {
        "online" => "Online",
        "away" or "afk" => "Away",
        "busy" => "Busy",
        "rp" or "roleplaying" => "Role-Playing",
        "lfp" or "lookingforparty" => "Looking for Party",
        "meld" or "lookingtomeld" => "Looking to Meld",
        var other => other,
    };
}
