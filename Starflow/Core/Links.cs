using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Starflow;

// A page waiting for a yes. Site is spelled the way browsers look it up, so letters made to look like others stand out.
public sealed record LinkAsk(string Url, string Site, string Who, DateTime At);

// The Open a Link card. It finds the link and asks. Only a click in the prompt opens anything, as other people send these.
// No Dalamud types, so it can be tested.
public static class Links
{
    public const string Tell = "tell";
    public const string AnyChat = "chat";
    public const string Mine = "mine";

    public static readonly string[] Keys = [Tell, AnyChat, Mine];
    public static readonly string[] Names = ["The Link in the Last Tell", "The Last Link in Any Chat", "My Own Link"];

    // What to put in a Tell or Chat card's text so only messages with a link count.
    public const string InText = "https:// | http:// | www.";

    private const int Max = 3;
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(5);
    private static readonly List<LinkAsk> waiting = [];
    private static readonly Regex Address = new(@"(?:https?://|www\.)[^\s<>""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static IReadOnlyList<LinkAsk> Waiting(DateTime now)
    {
        waiting.RemoveAll(a => now - a.At > Keep);
        return waiting;
    }

    public static void Done(LinkAsk ask) => waiting.Remove(ask);
    public static void Clear() => waiting.Clear();

    // The first web address in a text, or null.
    public static Uri? In(string? text)
    {
        foreach (System.Text.RegularExpressions.Match found in Address.Matches(text ?? string.Empty))
        {
            var url = found.Value.TrimEnd('.', ',', '!', '?', ';', ':', ')', ']', '}');
            if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && Fine(uri)) return uri;
        }
        return null;
    }

    // Web pages with a real name. Not your own network, and nothing that hides the site behind a sign-in name.
    private static bool Fine(Uri uri) =>
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.HostNameType == UriHostNameType.Dns
        && uri.UserInfo.Length == 0 && uri.IsDefaultPort && uri.IdnHost.Contains('.') && !uri.IdnHost.EndsWith(".local", StringComparison.OrdinalIgnoreCase);

    // Sites are "youtube.com | spotify.com", and cover music.youtube.com too. Blank is any.
    public static bool Allowed(Uri uri, string? sites)
    {
        var picked = (sites ?? string.Empty).Split('|', ',').Select(s => s.Trim()).Where(s => s.Length > 0)
            .Select(s => (In(s)?.IdnHost ?? s).Trim('/')).Select(s => s.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? s[4..] : s).ToList();
        return picked.Count == 0 || picked.Exists(s => uri.IdnHost.Equals(s, StringComparison.OrdinalIgnoreCase) || uri.IdnHost.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));
    }

    // What the card would ask about, or null and why not.
    public static LinkAsk? Find(Card card, World world, DateTime now, out string why)
    {
        why = string.Empty;
        if (card.Option == Mine)
        {
            var own = (card.Value ?? string.Empty).Trim();
            if (own.Length > 0 && !own.Contains("://") && !own.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) own = "https://" + own;
            if (In(own) is { } page) return new LinkAsk(page.AbsoluteUri, page.IdnHost, string.Empty, now);
            why = own.Length == 0 ? "Add a web address." : "That is not a web address Starflow can open.";
            return null;
        }
        var blocked = false;
        // Whoever set off the flow comes first, then anyone else.
        foreach (var line in world.Chat.Where(l => !l.Mine && (card.Option == AnyChat || l.Channel == "tell"))
            .OrderByDescending(l => world.About.Length > 0 && Subject.Name(l.Sender).Equals(Subject.Name(world.About), StringComparison.OrdinalIgnoreCase)).ThenBy(l => l.AgeSec))
        {
            if (In(line.Text) is not { } uri) continue;
            if (!Allowed(uri, card.Extra)) { blocked = true; continue; }
            return new LinkAsk(uri.AbsoluteUri, uri.IdnHost, line.Sender, now);
        }
        why = blocked ? "The link is not from one of your sites." : "No link in the last two minutes.";
        return null;
    }

    public static bool Ask(Card card, World world, DateTime now, out string said)
    {
        if (Find(card, world, now, out said) is not { } ask) return false;
        said = $"Asking about {ask.Site}";
        Waiting(now);
        if (waiting.Exists(a => a.Url == ask.Url)) return true;
        if (waiting.Count >= Max) waiting.RemoveAt(0);
        waiting.Add(ask);
        return true;
    }
}
