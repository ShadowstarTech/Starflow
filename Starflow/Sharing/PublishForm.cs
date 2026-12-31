using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Starflow;

// What Publish sends. Settings go out. Anything that is yours or names someone is left behind, and typed text only
// goes along when you tick it. No Dalamud types, so it can be tested.
public static class PublishForm
{
    public const int NameMax = 60;
    public const int AboutMax = 200;
    public const int CreditMax = 30;
    private const int CardsMax = 80;
    private const int FlowsMax = 25;
    private const int TypedMax = 160;
    private const int CodeMax = 40_000;
    private const string TextNote = "Write your own text";

    // Text someone typed on a card. Why is set when it can't go out, even ticked.
    public sealed record Typed(string CardId, string Kind, string Text, string Why);

    // One flow, or every flow in a folder.
    public sealed record Draft(List<FlowItem> Flows, string Name, string About, List<string> LeftOut, List<Typed> Typed)
    {
        public FlowItem Flow => Flows[0];
    }

    // people: player names Starflow knows of, yours first of all. keep: ids of the cards whose text you ticked.
    public static Draft? Make(FlowItem flow, string name, string about, IEnumerable<string> people, ICollection<string> keep)
    {
        if (!Share.TryRead(Share.One(flow), out var copies, out _)) return null;
        var copy = copies[0];
        copy.Name = name.Trim();
        copy.Notes = about.Trim();
        copy.Folder = string.Empty;
        return Finish(copies, string.Empty, name, about, people, keep);
    }

    // Every flow in a folder. The flows keep their own names, and the folder takes the one you publish it under.
    public static Draft? MakeFolder(IReadOnlyList<FlowItem> flows, string folder, string name, string about, IEnumerable<string> people, ICollection<string> keep)
    {
        var copies = FlowSwitch.Bundle(flows, folder, name.Trim().Length == 0 ? null : name);
        foreach (var copy in copies)
        {
            copy.Name = copy.Name.Trim();
            copy.Notes = string.Empty;
        }
        return copies.Count == 0 ? null : Finish(copies, Folders.Clean(copies[0].FolderKey.Split('/')[0]), name, about, people, keep);
    }

    private static Draft Finish(List<FlowItem> copies, string root, string name, string about, IEnumerable<string> people, ICollection<string> keep)
    {
        var names = Names(people);
        var ids = copies.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var draft = new Draft(copies, name.Trim(), about.Trim(), [], []);
        foreach (var copy in copies)
        {
            copy.Enabled = false;
            copy.SharedFrom = copy.SharedMark = null;
            foreach (var card in copy.Cards) Clean(card, names, keep, draft, FlowSwitch.Within(card, ids, root));
        }
        FlowSwitch.Renew(copies);
        return draft;
    }

    // together: the card points at flows that go out with it.
    private static void Clean(Card card, List<string> names, ICollection<string> keep, Draft draft, bool together)
    {
        card.Note = string.Empty;
        SavedLists.Untie(card);
        if (!RandomPick.Can(card)) card.More = [];
        var label = card.Label;
        void Drop(string note)
        {
            draft.LeftOut.Add(label);
            card.Off = true;
            card.Note = note;
        }

        // Nothing on it but which flows of the same folder it means.
        if (together) return;
        if (RandomPick.Each(card).Prepend(card).Select(c => CardTable.Find(c.Type)?.Yours?.Invoke(c)).FirstOrDefault(y => y is not null) is { } yours)
        {
            Drop("Pick your own " + yours);
            Empty(card);
            return;
        }
        // Who a card listens to. Without the name it would listen to everyone, so the card goes out off.
        if (Holds(card, TypedText.Names) && !Blank(card.Extra))
        {
            if (card.Type != CardType.Emote || card.Option != "by-me") Drop("Add your own name to look for");
            card.Extra = string.Empty;
        }
        if (People.Pick(card.Option, People.DoingKeys) == "at-name" && People.Asks(card) is not null && !Blank(card.Detail))
        {
            if (!card.Off) Drop("Add your own name to look for");
            card.Detail = string.Empty;
        }
        if (TypedOn(card, names) is { Count: > 0 } typed)
        {
            // Each line on its own, so the end of one and the start of the next don't read as a name.
            var text = string.Join('\n', typed);
            var why = typed.Select(t => Problem(t, names)).FirstOrDefault(w => w.Length > 0) ?? string.Empty;
            draft.Typed.Add(new Typed(card.Id, CardTable.Find(card.Type)?.Label ?? card.Type, text, why));
            if (why.Length > 0 || !keep.Contains(card.Id))
            {
                card.Off = true;
                card.Note = TextNote;
                ClearText(card);
            }
        }
        // Last look: a picked value that still holds a name, or an ID a plugin keeps for a character.
        if (!new[] { card.Value, card.Option, card.Extra, card.Detail, card.Part }.Concat(card.More).Any(t => Knows(t, names) || Id.IsMatch(t ?? string.Empty))) return;
        Drop("Pick your own");
        Empty(card);
    }

    private static void Empty(Card card)
    {
        card.Value = card.Option = card.Extra = card.Detail = string.Empty;
        card.Part = null;
        card.More = [];
    }

    private static bool Holds(Card card, TypedText where) => CardTable.Find(card.Type)?.Typed.HasFlag(where) == true;

    // The typed text on a card, or blank when what is there is a plain setting.
    private static List<string> TypedOn(Card card, List<string> names)
    {
        bool Plain(string? text) => OneWord.IsMatch(text ?? string.Empty) && !NamePart(text, names);
        var parts = new List<string>();
        if (Holds(card, TypedText.Value))
        {
            bool PlainValue(string value) => card.Type == CardType.Command ? PlainCommand(value) && !NamePart(value, names)
                : (card.Type == CardType.PlayerAction && PlayerActs.Key(card) != "tell") || OnlyTokens.IsMatch(value);
            string[] values = [card.Value, .. card.More];
            if (!values.All(PlainValue)) parts.AddRange(values);
        }
        if (Holds(card, TypedText.Extra) && !card.Extra.Split('\n').All(Plain)) parts.Add(card.Extra);
        if (Holds(card, TypedText.Option) && !Plain(card.Option)) parts.Add(card.Option);
        return parts.ConvertAll(p => p.Trim()).FindAll(p => p.Length > 0);
    }

    private static void ClearText(Card card)
    {
        if (Holds(card, TypedText.Value)) (card.Value, card.More) = (string.Empty, []);
        if (Holds(card, TypedText.Extra)) card.Extra = string.Empty;
        if (Holds(card, TypedText.Option)) card.Option = string.Empty;
    }

    // What the card table asks about a value.
    internal static bool IsPlainTravel(string value) => Travel.Contains(value.Trim());

    internal static bool IsSettingValue(string value) => SettingValue.IsMatch(value.Trim());

    internal static bool IsOnlyTokens(string value) => value.Contains('{') && OnlyTokens.IsMatch(value);

    internal static bool LooksLikeName(string value) => FullName.IsMatch(value);

    // Why typed text can't go out. Blank when it can.
    private static string Problem(string text, List<string> names)
    {
        if (text.Length > TypedMax) return $"Too long to share. Keep it to {TypedMax} characters.";
        if (Knows(text, names)) return "Has a player's name.";
        if (text.Contains('@')) return "Names a player or a world.";
        if (text != Links.InText && IsLink(text)) return "Has a link.";
        if (text.Split('\n').Any(l => l.Trim().Split(' ', 2) is { Length: 2 } parts && NamesSomeone.Contains(parts[0]) && !parts[1].TrimStart().StartsWith('<'))) return "This command names someone.";
        if (HouseAddress.IsMatch(text)) return "Could be a house address.";
        return FullName.IsMatch(text) ? "Could be a player's name. Write it another way to share it." : string.Empty;
    }

    // Why it can't go out yet. Empty when it can.
    public static List<string> Stops(Draft draft, string credit, IEnumerable<string> people)
    {
        var list = new List<string>();
        var names = Names(people);
        if (draft.Name.Length < 3) list.Add("Give it a name.");
        if (draft.About.Length < 3) list.Add("Say what it does in a line.");
        string[] texts = [draft.Name, draft.About, credit];
        if (texts.Any(IsLink)) list.Add("Leave links out of the name, description, and credit.");
        if (texts.Any(t => t.Contains('@') || Knows(t, names))) list.Add("Leave player names out of the name, description, and credit.");
        else if (FullName.IsMatch(credit)) list.Add("Use a nickname for the credit, not a character's name.");
        var several = draft.Flows.Count > 1;
        foreach (var flow in draft.Flows)
        {
            var head = several ? flow.Name + ": " : string.Empty;
            // Names of flows and folders inside it go out too.
            if (several && (flow.Name.Length > NameMax || new[] { flow.Name, flow.FolderKey }.Any(t => IsLink(t) || t.Contains('@') || Knows(t, names))))
                list.Add($"{Short(flow.Name)}: rename it first. Leave player names and links out.");
            if (!flow.Cards.Any(c => c.Section == Section.Do)) list.Add(head + "It needs a Do card.");
            else if (!flow.Cards.Any(c => c.Section == Section.Do && (!c.Off || c.Note != TextNote))) list.Add(head + "Nothing is left for it to do. Tick the text it needs.");
            if (flow.Cards.Count > CardsMax) list.Add($"{head}Keep it to {CardsMax} cards.");
            list.AddRange(Catalog.Missing(flow).Where(m => !Points(flow, m)).Select(m => $"{head}{m}."));
        }
        if (draft.Flows.Count > FlowsMax) list.Add($"Keep it to {FlowsMax} flows.");
        if (list.Count == 0 && Share.Code(draft.Flows, out _).Length > CodeMax) list.Add("It is too big to publish.");
        return list;
    }

    // The copies are not in your list, so a card that points at one of them only looks as if it had nothing to point at.
    private static bool Points(FlowItem flow, string missing) =>
        missing.EndsWith("flow that is still in your list", StringComparison.Ordinal) && flow.Cards.Any(c => FlowSwitch.Targets(c).Any());

    private static string Short(string text) => text.Length <= 40 ? text : text[..37] + "...";

    // Private details in a flow that is about to join the shared list. The tests hold every shared flow to this.
    public static List<string> Private(params IReadOnlyList<FlowItem> flows)
    {
        var all = flows.SelectMany(f => f.Cards).Select(c => c.Id).ToList();
        var draft = flows.Count == 1 ? Make(flows[0], flows[0].Name, flows[0].Notes, [], all) : MakeFolder(flows, flows[0].FolderKey.Split('/')[0], string.Empty, string.Empty, [], all);
        if (draft is null) return ["can't be read"];
        return [.. draft.LeftOut, .. draft.Typed.Where(t => t.Why.Length > 0).Select(t => $"{t.Text}: {t.Why}"),
            .. flows.SelectMany(f => f.Cards.Select(c => c.Note ?? string.Empty).Append(f.Notes ?? string.Empty)).Where(n => n.Contains('@') || IsLink(n))];
    }

    // The form sends you on to a thank-you page at the same address. A closed form or a sign-in page is somewhere else.
    public static bool Accepted(int status, Uri? landed) =>
        status is >= 200 and < 300 && landed is { Host: "docs.google.com" } && landed.AbsolutePath.EndsWith("/formResponse", StringComparison.Ordinal);

    // ---------- names ----------

    private static List<string> Names(IEnumerable<string> people) =>
        people.Select(p => p.Split('@')[0].Trim()).Where(n => n.Length > 4 && n.Contains(' ')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static bool Knows(string? text, List<string> names) =>
        !string.IsNullOrEmpty(text) && names.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));

    // One half of a name, on its own. Too common a word to refuse, so it only makes the text need a tick.
    private static bool NamePart(string? text, List<string> names)
    {
        var words = Regex.Split(text ?? string.Empty, @"[^\p{L}'\u2019\-]+");
        return names.SelectMany(n => n.Split(' ')).Any(p => p.Length > 2 && words.Contains(p, StringComparer.OrdinalIgnoreCase));
    }

    private static bool PlainCommand(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return true;
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (text.Contains('\n') || parts.Length > 4 || !CommandWord.IsMatch(parts[0])) return false;
        if (parts.Length == 1) return true;
        if (parts[0] == "/li") return parts.Length == 2 && Travel.Contains(parts[1]);
        return !Talks.Contains(parts[0]) && !NamesSomeone.Contains(parts[0]) && parts.Skip(1).All(p => PlainWord.IsMatch(p));
    }

    private static bool IsLink(string text) =>
        text.Contains("://", StringComparison.Ordinal) || text.Contains("www.", StringComparison.OrdinalIgnoreCase)
        || text.Contains("discord.gg", StringComparison.OrdinalIgnoreCase) || text.Contains("](", StringComparison.Ordinal)
        || text.Contains("/api/webhooks", StringComparison.OrdinalIgnoreCase);

    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);

    private static readonly HashSet<string> Travel = new(StringComparer.OrdinalIgnoreCase) { "home", "{home}", "fc", "apartment", "apt", "inn", "gc", "gcc", "auto", "house", "private", "island", "is", "w", "shared" };

    private static readonly HashSet<string> Talks = new(StringComparer.OrdinalIgnoreCase)
    {
        "/s", "/say", "/y", "/yell", "/sh", "/shout", "/p", "/party", "/a", "/alliance", "/fc", "/freecompany", "/r", "/reply", "/e", "/echo", "/em", "/emote",
        "/n", "/novice", "/beginner", "/b", "/pt", "/pvpteam", "/ls", "/linkshell", "/cwl", "/cwlinkshell", "/sea", "/search", "/searchcomment", "/scom", "/pcsearch",
        "/l1", "/l2", "/l3", "/l4", "/l5", "/l6", "/l7", "/l8", "/cwl1", "/cwl2", "/cwl3", "/cwl4", "/cwl5", "/cwl6", "/cwl7", "/cwl8",
        "/linkshell1", "/linkshell2", "/linkshell3", "/linkshell4", "/linkshell5", "/linkshell6", "/linkshell7", "/linkshell8",
        "/cwlinkshell1", "/cwlinkshell2", "/cwlinkshell3", "/cwlinkshell4", "/cwlinkshell5", "/cwlinkshell6", "/cwlinkshell7", "/cwlinkshell8",
    };

    private static readonly HashSet<string> NamesSomeone = new(StringComparer.OrdinalIgnoreCase)
    {
        "/t", "/tell", "/invite", "/inv", "/pcmd", "/partycmd", "/kick", "/leader", "/friendlist", "/flist", "/blacklist", "/blist", "/mutelist", "/fcmd", "/freecompanycmd",
        "/target", "/ta", "/targetpc", "/assist", "/as", "/follow", "/focustarget", "/ft", "/trade", "/duel", "/check", "/c", "/examine", "/lookat", "/ccheck",
    };

    private static readonly Regex SettingValue = new(@"^(-?\d+(\.\d+)?|on|off|true|false)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    // A number, a comparison, on or off, or one lower-case word.
    private static readonly Regex OneWord = new(@"^\s*[<>=!]*\s*(True|False|On|Off|[a-z0-9_.%\-]{0,40})\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex Id = new(@"\d{12,}|[0-9a-f]{8}-[0-9a-f]{4}-", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex OnlyTokens = new(@"^\s*(\{[\w:]+\}\s*)*$", RegexOptions.CultureInvariant);
    private static readonly Regex CommandWord = new(@"^/[a-z0-9]+$", RegexOptions.CultureInvariant);
    private static readonly Regex PlainWord = new(@"^[a-z0-9<>{}._:\-]{1,24}$", RegexOptions.CultureInvariant);
    // Two capitalised words of 2 to 15 letters, the way the game writes a character's name.
    private static readonly Regex FullName = new(@"\b\p{Lu}[\p{Ll}'\u2019\-]{1,14}\s+\p{Lu}[\p{L}'\u2019\-]{1,14}\b", RegexOptions.CultureInvariant);
    private static readonly Regex HouseAddress = new(@"\b(w|ward)\s*\d{1,2}\b|\b(p|plot|room|apt|apartment)\s*\d{1,3}\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
}
