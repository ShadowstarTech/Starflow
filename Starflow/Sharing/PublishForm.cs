using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Starflow;

// What Publish sends: a cleaned copy of the flow with a name and a line about it. No Dalamud types, so it can be tested.
public static class PublishForm
{
    // The service holds to the same limits.
    public const int NameMax = 60;
    public const int AboutMax = 200;
    public const int AuthorMax = 40;
    public const int CardsMax = 80;
    private const int CodeMax = 60_000;

    private const string WebhookNote = "Add your own webhook link";

    // The copy that goes out: off, in no folder, with new ids, and with webhook links taken out.
    public static FlowItem? Copy(FlowItem flow, string name, string about)
    {
        if (!Share.TryRead(Share.One(flow), out var copies, out _)) return null;
        var copy = copies[0];
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = name.Trim();
        copy.Notes = about.Trim();
        copy.Folder = string.Empty;
        copy.Enabled = false;
        foreach (var card in copy.Cards)
        {
            card.Id = Guid.NewGuid().ToString("N");
            if (card.Type != CardType.Webhook) continue;
            card.Value = string.Empty;
            card.Off = true;
            card.Note = WebhookNote;
        }
        return copy;
    }

    // Why it can't go out yet. Empty when it can.
    public static List<string> Stops(FlowItem copy)
    {
        var list = new List<string>();
        if (copy.Name.Length < 3) list.Add("Give it a name.");
        if (copy.Notes.Length < 3) list.Add("Say what it does in a line.");
        if (IsLink(copy.Name) || IsLink(copy.Notes)) list.Add("Leave links out of the name and description.");
        if (!copy.Cards.Any(c => c.Section == Section.Do && !c.Off)) list.Add("It needs a Do card that is on. Webhook cards go out switched off, because the link works like a password.");
        if (copy.Cards.Count > CardsMax) list.Add($"Keep it to {CardsMax} cards.");
        if (copy.Cards.SelectMany(Texts).Any(t => t.Contains("/api/webhooks", StringComparison.OrdinalIgnoreCase))) list.Add("A card has a webhook link in its text. Take it out first.");
        list.AddRange(Catalog.Missing(copy).Select(m => m + "."));
        if (list.Count == 0 && Share.Code([copy], out _).Length > CodeMax) list.Add("It is too big to publish.");
        return list;
    }

    // Things worth a second look before other people see them. mine: the characters Starflow has seen, as Name@World.
    public static List<string> Look(FlowItem copy, IEnumerable<string> mine)
    {
        var list = new List<string>();
        void Add(string what, Card card) => list.Add($"{what}: {card.Label}");
        var names = mine.Select(m => m.Split('@')[0].Trim()).Where(n => n.Length > 3).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var card in copy.Cards)
        {
            var value = (card.Value ?? string.Empty).Trim();
            if (Texts(card).Any(t => names.Any(n => t.Contains(n, StringComparison.OrdinalIgnoreCase)))) Add("Has your character's name", card);
            else if (card.Type == CardType.Character) Add("Has a character's name", card);
            else if (card.Type is CardType.NearbyName or CardType.Chat or CardType.Emote && HasPeople(card)) Add("May name other players", card);
            else if (card.Type == CardType.Command && (IsTell(value) || value.Contains('@'))) Add("May name another player", card);
            else if (card.Type == CardType.Housing && value.Any(char.IsDigit)) Add("Has a house address", card);
        }
        return list;
    }

    // Names only you have. Others can load the flow, then pick their own.
    public static bool HasOwnPicks(FlowItem copy) => copy.Cards.Any(c =>
        c.Type is CardType.Glamour or CardType.PenumbraMod or CardType.PenumbraCollection or CardType.Collection);

    public static string Body(FlowItem copy, string author, string version) => JsonSerializer.Serialize(new Dictionary<string, string>
    {
        ["name"] = copy.Name,
        ["about"] = copy.Notes,
        ["author"] = author.Trim(),
        ["version"] = version,
        ["code"] = Share.Code([copy], out _),
    });

    // The service answers { ok, message }.
    public static bool TryAnswer(string? text, out bool ok, out string message)
    {
        ok = false;
        message = string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(text ?? string.Empty);
            ok = doc.RootElement.GetProperty("ok").GetBoolean();
            message = doc.RootElement.GetProperty("message").GetString() ?? string.Empty;
            if (message.Length > 200) message = message[..200];
            return message.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static IEnumerable<string> Texts(Card card) => new[] { card.Value, card.Option, card.Extra, card.Note }.Select(t => t ?? string.Empty);

    private static bool HasPeople(Card card) => card.Type == CardType.NearbyName || (!string.IsNullOrWhiteSpace(card.Extra) && card.Option != "by-me");

    private static bool IsTell(string command) => command.Split(' ', 2)[0].ToLowerInvariant() is "/tell" or "/t";

    private static bool IsLink(string text) =>
        text.Contains("://", StringComparison.Ordinal) || text.Contains("www.", StringComparison.OrdinalIgnoreCase)
        || text.Contains("discord.gg", StringComparison.OrdinalIgnoreCase) || text.Contains("](", StringComparison.Ordinal);
}
