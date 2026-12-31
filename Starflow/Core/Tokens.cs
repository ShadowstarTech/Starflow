using System;
using System.Text;

namespace Starflow;

// {zone}, {job}, {world} and the rest of All. Unknown tokens stay as written.
public static class Tokens
{
    public sealed record Token(string Name, string Hint, Func<World, string> Read);

    // Every value Starflow reads from the game. The help page lists these; commands, notices, comments, and webhooks fill them.
    public static readonly Token[] All =
    [
        new("name", "Your character name", w => w.CharacterName),
        new("job", "Job abbreviation, e.g. WHM", w => w.JobAbbr),
        new("jobname", "Job name, e.g. White Mage", w => w.JobName),
        new("role", "Tank, Healer, DPS, Crafter, Gatherer", w => w.Role),
        new("level", "Your level", w => w.Level > 0 ? w.Level.ToString() : string.Empty),
        new("zone", "Zone name", w => w.TerritoryName),
        new("zoneid", "Territory id", w => w.TerritoryId.ToString()),
        new("region", "Region name", w => w.RegionName),
        new("place", "Town, Dungeon, Housing, Field…", w => w.PrimaryPlace()),
        new("duty", "Duty name while in one", w => w.DutyName),
        new("world", "Current world", w => w.WorldName),
        new("home", "Home world", w => w.HomeWorldName),
        new("dc", "Data center", w => w.DataCenterName),
        new("district", "Housing district", w => w.Housing.InWard ? w.Housing.District : string.Empty),
        new("ward", "Housing ward", w => w.Housing.InWard ? w.Housing.Ward.ToString() : string.Empty),
        new("plot", "Housing plot", w => w.Housing.Plot > 0 ? w.Housing.Plot.ToString() : string.Empty),
        new("room", "Apartment or chamber number", w => w.Housing.Room > 0 ? w.Housing.Room.ToString() : string.Empty),
        new("address", "The whole housing address", w => w.Housing.InWard ? w.Housing.Line() : string.Empty),
        new("party", "Party members, you included", w => w.PartySize.ToString()),
        new("group", "solo, light, full, alliance", w => w.Group),
        new("nearby", "Players within 30 yalms", w => w.Nearby.ToString()),
        new("near", "The player closest to you", w => Closest(w.People)?.Name ?? string.Empty),
        new("neardistance", "How far away they are, in yalms", w => Closest(w.People) is { } p ? p.Far.ToString("0") : string.Empty),
        new("performer", "The closest player playing music", w => Closest(w.People.FindAll(p => p.Music))?.Name ?? string.Empty),
        new("tight", "Most people within 5 yalms of each other", w => People.Tightest(w.People, People.TightUsual).ToString()),
        new("area", "The named part of the zone you are in", w => w.SubArea.Length > 0 ? w.SubArea : w.Area),
        new("fishingspot", "The fishing hole you are at", w => System.Linq.Enumerable.FirstOrDefault(w.FishingHoles, h => h.Edge <= 0)?.Name ?? string.Empty),
        new("target", "Target name", w => w.TargetName),
        new("targetjob", "Target's job, if a character", w => w.TargetJob),
        new("mount", "Mount name while mounted", w => w.Mount),
        new("minion", "Your minion, while it is out", w => w.Minion),
        new("accessory", "Fashion accessory you have out", w => w.Accessory),
        new("who", "The player who set off this flow", w => Subject.Name(w.About)),
        new("whofirst", "Their first name", w => Subject.Name(w.About).Split(' ')[0]),
        new("regular", "The closest of your regulars", w => Regulars.Near(w)?.Name ?? string.Empty),
        new("regularnote", "Your note on who set off this flow, or on the closest regular", Regulars.Note),
        new("opening", "Your opening hours, e.g. Open until 23:00", w => OpenHours.Say(w.Venue.Hours, w.Now)),
        new("visitors", "How many came by, from a Door Count card", _ => VenueBook.Door.Came.ToString()),
        new("mostatonce", "The most visitors at once", _ => VenueBook.Door.Most.ToString()),
        new("inside", "Visitors here now", _ => VenueBook.Door.Inside.ToString()),
        new("song", "The song your set list is on", w => w.Venue.Songs.Song),
        new("nextsong", "The song after it", w => w.Venue.Songs.After),
        new("down", "Party members who are knocked out", w => string.Join(", ", System.Linq.Enumerable.Select(w.Party.FindAll(u => u.Down), u => u.Name))),
        new("event", "What was said by the plugin, or on screen, that set off this flow", w => string.Join(", ", w.Said)),
        new("event1", "The first piece of it. {event2} to {event5} are the next ones", w => Piece(w, 0)),
        new("event2", "The second piece", w => Piece(w, 1)),
        new("event3", "The third piece", w => Piece(w, 2)),
        new("event4", "The fourth piece", w => Piece(w, 3)),
        new("event5", "The fifth piece", w => Piece(w, 4)),
        new("targeter", "Nearest player targeting you", w => w.Targeters.Count > 0 ? w.Targeters[0] : string.Empty),
        new("emoter", "Who last used an emote on you", w => w.LastEmoteOnMe?.Who ?? string.Empty),
        new("emote", "The last emote used on you", w => w.LastEmoteOnMe?.Name ?? string.Empty),
        new("busy", "Other plugins busy right now", w => string.Join(", ", w.BusyPlugins)),
        new("status", "Your online status", w => w.OnlineStatus),
        new("weather", "Weather now", w => w.Weather),
        new("lastweather", "Weather in the window before", w => w.WeatherBefore),
        new("nextweather", "Weather in the next window", w => w.WeatherNext),
        new("dailyreset", "Time until the daily reset, e.g. 3 h 12 min", w => GameTimes.Until("daily", w.Unix)),
        new("weeklyreset", "Time until the weekly reset", w => GameTimes.Until("weekly", w.Unix)),
        new("oceanboat", "Time until ocean fishing opens", w => GameTimes.Until("ocean", w.Unix)),
        new("cactpot", "Time until the Jumbo Cactpot drawing", w => GameTimes.Until("cactpot", w.Unix, w.HomeRegion)),
        new("housinglottery", "Where the housing lottery is, e.g. Entries close in 2 d 4 h", w => GameTimes.Housing(w.Unix)),
        new("bagspace", "Free bag slots", w => w.Belongings?.FreeSlots.ToString() ?? string.Empty),
        new("gil", "Gil you carry", w => w.Belongings?.Gil.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty),
        new("durability", "Your most worn piece of gear, in percent", w => w.Belongings?.LowestDurability.ToString() ?? string.Empty),
        new("answer", "What you picked on an Ask a Question card", w => w.Answer),
        new("retainers", "Retainers back from a venture", w => w.Daily("retainers", null)?.ToString() ?? string.Empty),
        new("leves", "Leve allowances", w => w.Daily("leves", null)?.ToString() ?? string.Empty),
        new("allied", "Allied society quests left today", w => w.Daily("allied", null)?.ToString() ?? string.Empty),
        new("deliveries", "Custom deliveries left this week", w => w.Daily("deliveries", null)?.ToString() ?? string.Empty),
        new("tomes", "Weekly tomestones you can still earn", w => w.Daily("tomes", null)?.ToString() ?? string.Empty),
        new("mgp", "Your MGP", w => w.Daily("mgp", null)?.ToString() ?? string.Empty),
        new("time", "Local time, HH:mm", w => w.Now.ToString("HH:mm")),
        new("date", "Local date, yyyy-MM-dd", w => w.Now.ToString("yyyy-MM-dd")),
        new("day", "Local weekday", w => w.Now.DayOfWeek.ToString()),
        new("et", "Eorzea time, HH:mm", w => $"{w.EorzeaHour:00}:{w.EorzeaMinute:00}"),
        new("hp", "Your HP", w => w.Me.Present ? w.Me.Hp.ToString() : string.Empty),
        new("hpp", "Your HP percent", w => w.Me.MaxHp > 0 ? (w.Me.Hp * 100 / w.Me.MaxHp).ToString() : string.Empty),
        new("mp", "Your MP", w => w.Me.Present ? w.Me.Mp.ToString() : string.Empty),
        new("chatsender", "Who sent the latest chat line", w => w.LastChat?.Sender ?? string.Empty),
        new("chatmessage", "The latest chat line", w => w.LastChat?.Text ?? string.Empty),
        new("chatchannel", "Channel of the latest chat line", w => w.LastChat?.Channel ?? string.Empty),
        new("tellsender", "Who sent the latest tell", w => w.LastTell?.Sender ?? string.Empty),
        new("tellmessage", "What the latest tell says", w => w.LastTell?.Text ?? string.Empty),
        new("missed", "Tells that came while you were away", w => w.MissedTells.ToString()),
        new("missedfrom", "Who sent the missed tells", w => string.Join(", ", w.MissedFrom)),
        new("inviter", "Who last invited or asked you", w => w.Last(Moments.Invited)?.Who ?? string.Empty),
        new("invite", "What they invited you to, e.g. Party", w => w.Last(Moments.Invited) is { } m ? HappenedCards.Name(HappenedCards.InviteKeys, HappenedCards.InviteNames, m.What) : string.Empty),
        new("friend", "Who last logged in or out", w => w.Last(Moments.Friend)?.Who ?? string.Empty),
        new("partner", "Who last joined or left your party", w => w.Last(Moments.Party)?.Who ?? string.Empty),
        new("dutypop", "The duty that last popped or started", w => w.Last(Moments.Duty)?.Who ?? string.Empty),
        new("comment", "Your search comment, once the game has loaded it", w => w.SearchComment),
        new("pfcomment", "The comment on your last Party Finder listing", w => w.PartyFinderComment),
        new("moodles", "Moodles you have on", w => w.Moodles is { } on ? string.Join(", ", System.Linq.Enumerable.Select(on, m => m.Title)) : string.Empty),
        new("commends", "Commendations just received", w => Eval.CommendsWithin(w, 600).ToString()),
        new("allcommends", "All your commendations", w => w.Commends.ToString()),
    ];

    private static Person? Closest(System.Collections.Generic.List<Person> people) => System.Linq.Enumerable.MinBy(people, p => p.Far);

    // The longest text after the bar in {target|nobody}.
    private const int InsteadMax = 80;

    public static readonly string[] Names = Array.ConvertAll(All, t => t.Name);

    public static string Fill(string text, World world)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{')) return text ?? string.Empty;
        return Fill(text, key => Lookup(key, world));
    }

    public static string Fill(string text, Func<string, string?> lookup)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{')) return text ?? string.Empty;
        var sb = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var open = text.IndexOf('{', i);
            if (open < 0)
            {
                sb.Append(text, i, text.Length - i);
                break;
            }
            var close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                sb.Append(text, i, text.Length - i);
                break;
            }
            sb.Append(text, i, open - i);
            var key = text[(open + 1)..close];
            // {target|nobody}: what to say when there is no target.
            var bar = key.IndexOf('|');
            var instead = bar > 0 ? key[(bar + 1)..] : string.Empty;
            if (bar > 0) key = key[..bar];
            var value = key.Length > 0 && key.Length <= Longest(key) && instead.Length <= InsteadMax && !key.Contains('{') && !instead.Contains('{') ? lookup(key.Trim().ToLowerInvariant()) : null;
            if (value is { Length: 0 }) value = instead;
            if (value is null)
            {
                // Not a token. Keep the brace and look again from the next character, so a JSON
                // body's outer { } does not swallow the tokens inside it.
                sb.Append('{');
                i = open + 1;
                continue;
            }
            sb.Append(value);
            i = close + 1;
        }
        return sb.ToString();
    }

    // Text from another plugin: {live:Plugin/path}, {ask:Plugin.Function}, and {event1/part} for a piece that holds several.
    public const string Live = "live:", Asked = "ask:";
    private const int PluginKeyMax = 200;

    private static int Longest(string key)
    {
        var start = key.TrimStart();
        if (start.StartsWith(Live, StringComparison.OrdinalIgnoreCase) || start.StartsWith(Asked, StringComparison.OrdinalIgnoreCase)
            || (start.StartsWith("event", StringComparison.OrdinalIgnoreCase) && start.IndexOf('/') is 5 or 6)) return PluginKeyMax;
        return Saved(key) ? 48 : 16;
    }

    private static string? FromPlugin(string key, World w)
    {
        var slash = key.IndexOf('/');
        if (key.StartsWith(Live, StringComparison.Ordinal))
            return slash < 0 ? string.Empty : Eval.LiveText(key[Live.Length..slash], key[(slash + 1)..]) ?? string.Empty;
        if (key.StartsWith(Asked, StringComparison.Ordinal))
            return Eval.AskedText(slash < 0 ? key[Asked.Length..] : key[Asked.Length..slash], slash < 0 ? string.Empty : key[(slash + 1)..]) ?? string.Empty;
        if (slash is not (5 or 6) || !key.StartsWith("event", StringComparison.Ordinal)) return null;
        var piece = slash == 5 ? 0 : key[5] - '1';
        return piece is < 0 or > 4 ? null : AnswerParts.One(Piece(w, piece), key[(slash + 1)..]) ?? string.Empty;
    }

    private static string Piece(World w, int index) => index < w.Said.Length ? w.Said[index] : string.Empty;

    private static bool Saved(string key) => key.TrimStart().StartsWith(SavedValues.Prefix, StringComparison.OrdinalIgnoreCase) || key.TrimStart().StartsWith(Timers.Prefix, StringComparison.OrdinalIgnoreCase);

    // "{chatmessage}" or "{x} rest" as a command would let a token pick the command. Only arguments may be tokens.
    public static bool HeadIsToken(string command)
    {
        var head = (command ?? string.Empty).TrimStart().Split(' ', 2)[0];
        return head.Contains('{');
    }

    private static string? Lookup(string key, World w)
    {
        // A saved value that is not there yet is blank, not an unknown token.
        if (key.StartsWith(Timers.Prefix, StringComparison.Ordinal)) return w.TimerLeft(key[Timers.Prefix.Length..]) is > 0 and var left ? Timers.Say(left) : string.Empty;
        if (Saved(key)) return w.SavedText(key[SavedValues.Prefix.Length..]);
        if (FromPlugin(key, w) is { } said) return said;
        if (key == "homeworld") key = "home";
        foreach (var token in All)
        {
            if (token.Name == key) return token.Read(w);
        }
        return null;
    }
}
