using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Starflow;

// One Moodle, from the Moodles plugin. Path is where it sits in that plugin's list, such as Battery/80%.
public sealed record MoodleInfo(string Id, string Title, string Path)
{
    public string Folder => Path.LastIndexOf('/') is > 0 and var i ? Path[..i] : string.Empty;
    public string Name => Path.Length > 0 ? Path : Title;
}

// Finding and grouping Moodles. No Dalamud types, so it can be tested. Bridges.Moodles talks to the plugin.
public static class Moodles
{
    public const string PutOn = "on";
    public const string TakeOff = "off";
    public const string Preset = "preset";
    public const string ClearAll = "clear";

    // A preset or a clean sweep can change any of them, so all go back together.
    public const string All = "moodle:all";

    public static readonly string[] Keys = [PutOn, TakeOff, Preset, ClearAll];
    public static readonly string[] Names = ["Put On", "Take Off", "Use a Preset", "Take Off Every Moodle"];

    private static readonly Regex Markup = new(@"\[/?(color|glow|i)(=[^\]]*)?\]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // Titles can carry color and glow tags.
    public static string Plain(string? title) => Markup.Replace(title ?? string.Empty, string.Empty).Trim();

    // By id, then the whole path, then the title. A title that fits two in different folders fits neither.
    public static MoodleInfo? Find(IReadOnlyList<MoodleInfo> all, string? id, string? text)
    {
        if (!string.IsNullOrWhiteSpace(id) && all.FirstOrDefault(m => Same(m.Id, id)) is { } known) return known;
        var name = (text ?? string.Empty).Trim();
        if (name.Length == 0) return null;
        if (all.FirstOrDefault(m => Same(m.Id, name) || Same(m.Path, name)) is { } exact) return exact;
        var titled = all.Where(m => Same(m.Title, name)).Take(2).ToList();
        return titled.Count == 1 ? titled[0] : null;
    }

    public static bool On(IReadOnlyList<MoodleInfo> on, string? id, string value)
    {
        if (!string.IsNullOrWhiteSpace(id)) return on.Any(m => Same(m.Id, id));
        return value.Length == 0 ? on.Count > 0 : on.Any(m => Match.AnyTerm(m.Title, value) || Match.AnyTerm(m.Path, value));
    }

    // The Moodles one card or savestate is in charge of. One "id|name" on each line of the card's Extra.
    public static List<(string Id, string Name)> Group(string? extra) =>
        (extra ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split('|', 2)).Where(p => p[0].Length > 0)
            .Select(p => (p[0], p.Length > 1 ? p[1] : p[0])).ToList();

    public static string Pack(IEnumerable<(string Id, string Name)> group) =>
        string.Join('\n', group.DistinctBy(g => g.Id, StringComparer.OrdinalIgnoreCase).Select(g => $"{g.Id}|{g.Name.Replace('\n', ' ')}"));

    // What a Moodle card puts back: one Moodle, or a whole folder when it takes off the others in it.
    // Blank for a name typed by hand until the plugin has found the Moodle behind it.
    public static string? Slot(Card card, string id, string path)
    {
        if (card.Option is Preset or ClearAll) return card.Back ? All : null;
        if (card.Option is not (PutOn or TakeOff) || id.Length == 0) return null;
        var folder = new MoodleInfo(id, string.Empty, path).Folder;
        return card.Option == PutOn && card.Flag && folder.Length > 0 ? "moodle:in " + folder : "moodle:" + id;
    }

    private static bool Same(string a, string b) => a.Equals(b.Trim(), StringComparison.OrdinalIgnoreCase);
}

// The Moodles savestate. Outside a loading screen, a change is yours and is remembered. Around one, Moodles tends
// to lose or swap them, so what was remembered goes back on instead.
public sealed class MoodleKeep
{
    public enum Next
    {
        Nothing,
        Save,
        Restore,
        GaveUp,
    }

    // How long the game and Moodles get to settle after a loading screen.
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(6);
    // A change has to last this long, so one on the way into a loading screen is not taken as yours.
    public static readonly TimeSpan Steady = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(4);
    private const int TriesMax = 3;

    private HashSet<string>? baseline;
    private HashSet<string>? changed;
    private DateTime changedAt;
    private DateTime? arrival;
    private DateTime from;
    private DateTime triedAt;
    private bool started;
    private bool pending;
    private int tries;

    // On: which of the group you have on now, or null when Moodles is not answering. Saved: what was remembered, or null.
    public Next Step(IReadOnlyCollection<string>? on, IReadOnlyCollection<string>? saved, DateTime? arrived, DateTime now, bool mayAct)
    {
        if (on is null)
        {
            // Moodles is off or reloading. When it is back, it may not remember either.
            if (started) Wait(now);
            return Next.Nothing;
        }
        if (!started)
        {
            started = true;
            arrival = arrived;
            // Just logged in, or the flow was switched on in the middle of play, where what you have on is what counts.
            if (arrived is { } at && now - at < Fresh) Wait(at);
        }
        else if (arrived != arrival)
        {
            arrival = arrived;
            Wait(arrived ?? now);
        }

        if (pending)
        {
            if (now - from < Settle) return Next.Nothing;
            if (saved is null || Same(on, saved))
            {
                pending = false;
                baseline = [.. on];
                return saved is null && on.Count > 0 ? Next.Save : Next.Nothing;
            }
            if (!mayAct || (tries > 0 && now - triedAt < Retry)) return Next.Nothing;
            if (tries >= TriesMax)
            {
                pending = false;
                baseline = [.. on];
                return Next.GaveUp;
            }
            tries++;
            triedAt = now;
            return Next.Restore;
        }

        if (baseline is null)
        {
            baseline = [.. on];
            return saved is null ? (on.Count > 0 ? Next.Save : Next.Nothing) : Same(on, saved) ? Next.Nothing : Next.Save;
        }
        if (Same(on, baseline))
        {
            changed = null;
            return Next.Nothing;
        }
        if (changed is null || !Same(on, changed))
        {
            changed = [.. on];
            changedAt = now;
            return Next.Nothing;
        }
        if (now - changedAt < Steady) return Next.Nothing;
        baseline = changed;
        changed = null;
        return Next.Save;
    }

    private void Wait(DateTime since)
    {
        pending = true;
        from = since;
        tries = 0;
        changed = null;
    }

    private static bool Same(IReadOnlyCollection<string> a, IReadOnlyCollection<string> b) =>
        a.Count == b.Count && a.All(x => b.Contains(x, StringComparer.OrdinalIgnoreCase));
}
