using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Something that happened a moment ago. Kind is one of Moments' names, What the sort of it, Who a player, place, or duty.
public sealed record Moment(string Kind, string What, string Who, double AgeSec, int Count = 1);

// The last few minutes of things that happen once rather than stay true: invites, friends logging in, arrivals.
// No Dalamud types, so it can be tested. GameWatch feeds it from the game.
public sealed class Moments
{
    public const string Invited = "invited";
    public const string Friend = "friend";
    public const string Party = "party";
    public const string Arrived = "arrived";
    public const string Commended = "commended";
    public const string Duty = "duty";
    public const string Moodle = "moodle";
    // Who is the text that showed on screen.
    public const string Screen = "screen";
    public const string Look = "look";
    // What is the item's number, Who its name, and Count how many.
    public const string Item = "item";
    // What is the job's short name, Who its name, and Count the new level.
    public const string Level = "level";
    // What is the sync plugin, by its card key.
    public const string Sync = "sync";

    private const int Max = 60;
    // Messages come often. These don't push the rest out.
    private const int ScreenMax = 10;
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(10);
    private readonly List<(DateTime At, string Kind, string What, string Who, int Count)> lines = [];
    private readonly object gate = new();

    public void Add(string kind, string what, string who, DateTime now, int count = 1)
    {
        lock (gate)
        {
            // The game can say one thing in two ways, such as a Free Company member who is also a friend.
            if (kind == Friend && lines.Exists(l => l.Kind == kind && l.What == what && l.Who == who && now - l.At < TimeSpan.FromMinutes(1))) return;
            if (kind is Screen or Item && lines.Count(l => l.Kind == kind) >= ScreenMax) lines.RemoveAt(lines.FindIndex(l => l.Kind == kind));
            lines.Add((now, kind, what, who, count));
            if (lines.Count > Max) lines.RemoveAt(0);
        }
    }

    public List<Moment> Recent(DateTime now)
    {
        lock (gate)
        {
            lines.RemoveAll(l => now - l.At > Keep);
            return lines.ConvertAll(l => new Moment(l.Kind, l.What, l.Who, (now - l.At).TotalSeconds, l.Count));
        }
    }

    public void Clear()
    {
        lock (gate) lines.Clear();
        lastCharacter = string.Empty;
        lastCommends = 0;
        MissedTells = 0;
        missed.Clear();
    }

    // ---------- arriving ----------

    private string lastCharacter = string.Empty;
    private uint lastZone;
    private string lastWorld = string.Empty;
    // When the last loading screen ended, or null before the first one Starflow saw.
    public DateTime? LastArrival { get; private set; }
    // Set at the title screen, so loading the plugin in the middle of play does not look like a login.
    public bool LoggedOut { get; set; }

    // Called on each check. Moving waits until the loading screen is over, so the moment is still fresh when a flow can start.
    public void At(string character, string world, uint zone, string zoneName, bool moving, DateTime now)
    {
        if (character.Length == 0 || moving) return;
        var known = lastCharacter.Length > 0;
        if (LoggedOut || (known && (lastCharacter, lastWorld, lastZone) != (character, world, zone))) LastArrival = now;
        if (LoggedOut || (known && lastCharacter != character)) Add(Arrived, "login", character.Split('@')[0], now);
        else if (known)
        {
            if (lastWorld != world && world.Length > 0) Add(Arrived, "world", world, now);
            if (lastZone != zone) Add(Arrived, "zone", zoneName, now);
        }
        if (lastCharacter != character) lastCommends = 0;
        LoggedOut = false;
        (lastCharacter, lastWorld, lastZone) = (character, world, zone);
    }

    // The checks had stopped and start again. What changed in between is old news.
    public void Rest()
    {
        LoggedOut = false;
        lastCharacter = string.Empty;
        lastCommends = 0;
    }

    // ---------- commendations ----------

    private int lastCommends;

    // The running total. The game's own message can come once for several, so the difference fills in the rest.
    public void Commends(int total, DateTime now)
    {
        var got = lastCommends > 0 ? total - lastCommends : 0;
        if (total > 0) lastCommends = total;
        if (got <= 0) return;
        int said;
        lock (gate) said = lines.Where(l => l.Kind == Commended && now - l.At < TimeSpan.FromMinutes(1)).Sum(l => l.Count);
        if (got > said) Add(Commended, string.Empty, string.Empty, now, got - said);
    }

    // ---------- missed tells ----------

    private const int MissedMax = 50;
    private readonly List<(DateTime At, string Who, string Text)> missed = [];
    private bool away;

    public int MissedTells { get; private set; }
    public IReadOnlyList<(DateTime At, string Who, string Text)> Missed => missed;
    public IEnumerable<string> MissedFrom => missed.Select(m => m.Who).Distinct(StringComparer.OrdinalIgnoreCase);
    public bool Away => away;

    // Away means set to Away or Busy, or the game is behind another window. Going away starts a new count.
    // True when you just came back.
    public bool SetAway(bool now)
    {
        if (now && !away) SeenMissed();
        var back = away && !now;
        away = now;
        return back;
    }

    public void TellFrom(string who, string text, DateTime now)
    {
        if (!away) return;
        MissedTells++;
        missed.Add((now, who, text));
        if (missed.Count > MissedMax) missed.RemoveAt(0);
    }

    public void SeenMissed()
    {
        MissedTells = 0;
        missed.Clear();
    }
}
