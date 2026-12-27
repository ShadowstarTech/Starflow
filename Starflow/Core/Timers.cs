using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

[Serializable]
public sealed class RunningTimer
{
    public string Name { get; set; } = string.Empty;
    public DateTime Ends { get; set; }
    public bool Show { get; set; }
    // Started by /fl timer, so Starflow says when it is done.
    public bool Tell { get; set; }
}

// Timers with a name, kept in the settings file, so they outlast a restart. No Dalamud types, so it can be tested.
public static class Timers
{
    public const string Prefix = "t:", Stop = "stop", Running = "running", Usual = "Timer";
    public const int UsualMs = 600_000, MostMs = 86_400_000, NameMax = 30, Most = 20;
    // How long a finished one is remembered, and how long it stays on screen.
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(10);
    private const double Shows = 8;

    public static string Name(string? text) => (text ?? string.Empty).Replace("{", string.Empty).Replace("}", string.Empty).Replace("|", string.Empty).Trim() is { Length: > 0 } name
        ? name.Length > NameMax ? name[..NameMax].Trim() : name : Usual;

    public static int Length(Card card) => card.WaitMs > 0 ? Math.Min(card.WaitMs, MostMs) : UsualMs;

    public static bool Start(List<RunningTimer> all, string name, int milliseconds, DateTime now, bool show, bool tell = false)
    {
        all.RemoveAll(t => Same(t, name) || now - t.Ends > Keep);
        if (all.Count >= Most) return false;
        all.Add(new RunningTimer { Name = Name(name), Ends = now.AddMilliseconds(milliseconds), Show = show, Tell = tell });
        return true;
    }

    public static bool End(List<RunningTimer> all, string name) => all.RemoveAll(t => Same(t, name)) > 0;

    // Seconds left. Below zero is how long ago it ran out, and null is no such timer.
    public static double? Left(IEnumerable<RunningTimer> all, string? name, DateTime now) => all.FirstOrDefault(t => Same(t, name)) is { } timer ? (timer.Ends - now).TotalSeconds : null;

    public static List<RunningTimer> OnScreen(IEnumerable<RunningTimer> all, DateTime now) => [.. all.Where(t => t.Show && (now - t.Ends).TotalSeconds < Shows).OrderBy(t => t.Ends)];

    public static string Say(double seconds)
    {
        var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return left.TotalHours >= 1 ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}" : $"{left.Minutes}:{left.Seconds:00}";
    }

    // "10 Tea", "90s Tea", "1h Tea", or only a time. A bare number is minutes.
    public static bool TryRead(string? text, out int milliseconds, out string name)
    {
        var bits = (text ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        (milliseconds, name) = (0, Name(bits.Length > 1 ? bits[1] : null));
        if (bits.Length == 0) return false;
        var word = bits[0].ToLowerInvariant();
        var unit = word[^1] switch { 's' => 1_000d, 'h' => 3_600_000d, _ => 60_000d };
        if (!double.TryParse(word.TrimEnd('s', 'm', 'h'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number)) return false;
        var length = number * unit;
        if (length is not (>= 1_000 and <= MostMs)) return false;
        milliseconds = (int)length;
        return true;
    }

    private static bool Same(RunningTimer timer, string? name) => timer.Name.Equals(Name(name), StringComparison.OrdinalIgnoreCase);
}
