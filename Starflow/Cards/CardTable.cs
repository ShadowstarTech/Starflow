using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Every card type Starflow has.
public static class CardTable
{
    public static readonly IReadOnlyList<CardInfo> All =
    [
        .. YouCards.All, .. WhereCards.All, .. NearCards.All, .. PeopleCards.All, .. TimeCards.All, .. OrderCards.All, .. DailyCards.All, .. VenueCards.All, .. HappenedCards.All, .. ReactionCards.All, .. PluginWhenCards.All, .. FlowCards.All,
        .. BasicCards.All, .. AlertCards.All, .. StatusCards.All, .. LookCards.All, .. PlayerCards.All, .. PluginDoCards.All, .. TravelCards.All,
    ];

    private static readonly Dictionary<string, CardInfo> ByType = All.ToDictionary(c => c.Type, StringComparer.Ordinal);

    public static CardInfo? Find(string? type) => type is not null && ByType.TryGetValue(type, out var info) ? info : null;

    // ---------- words the rows share ----------

    internal static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    internal static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);

    // "Zone Mist", "Zone: Mist, The Goblet", or "Zone: Any of 12".
    internal static string Listed(string head, Card card, string blank, Func<string, string>? name = null) => SavedLists.NameOf(card) is { Length: > 0 } list ? $"{head}: {list}" : ValueList.Parts(card.Value).Count switch
    {
        0 => $"{head} {blank}",
        1 => $"{head} {ValueList.Say(card.Value, card.All, name)}",
        _ => $"{head}: {ValueList.Say(card.Value, card.All, name)}",
    };

    // Who a card listens to: the saved list's name, up to three names, or "Any of 5".
    internal static string Names(Card card, ListField at = ListField.Extra) =>
        SavedLists.NameOf(card, at) is { Length: > 0 } list ? list : at != ListField.Value && SavedLists.FitsNothing(card, at) ? "Nobody" : ValueList.Say(SavedLists.Raw(card, at));

    internal static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    internal static string? NeedsValue(Card card, string what) => Blank(card.Value) ? what : null;

    internal static int Seconds(Card card, int usual = 5) => card.Number > 0 ? card.Number : usual;

    internal static string From(string? who) => Blank(who) ? string.Empty : $" from {who!.Trim()}";

    internal static string Clip(string text) => text.Length <= 60 ? text : text[..57] + "...";

    // AutoRetainer.PluginState.IsBusy -> AutoRetainer IsBusy
    internal static string Share(string? name, string fallback) =>
        Blank(name) ? fallback : IpcNames.Short(name) is var s && s == name!.Trim() ? s : $"{IpcNames.Prefix(name)} {s}";

    internal static string Args(string? extra) => Blank(extra) ? string.Empty : $"({string.Join(", ", extra!.Split('\n'))})";

    // InDuty -> In Duty. PvP stays PvP.
    public static string Spaced(string? key)
    {
        var text = key ?? string.Empty;
        var words = new System.Text.StringBuilder(text.Length + 4);
        for (var i = 0; i < text.Length; i++)
        {
            if (i > 0 && char.IsUpper(text[i]) && char.IsLower(text[i - 1]) && text != "PvP") words.Append(' ');
            words.Append(text[i]);
        }
        return words.ToString();
    }
}
