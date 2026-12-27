using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Starflow;

// Volumes that change over a few seconds. One for each slot, so a new one takes over from the old.
// No Dalamud types, so it can be tested.
public sealed class Fades
{
    public const int Most = 30_000;
    // Often enough to sound smooth.
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(50);

    private sealed class Fade
    {
        public required double From, To;
        public required string End;
        public required TimeSpan Start, Length;
        public required Action<string> Write;
        public TimeSpan Next;
        public string Last = string.Empty;
    }

    private readonly Dictionary<string, Fade> running = new(StringComparer.Ordinal);
    // How long the last fade of a slot took, so putting it back takes as long.
    private readonly Dictionary<string, int> lengths = new(StringComparer.Ordinal);
    private TimeSpan now;

    // Only volumes: a slider, and nothing else changes with it.
    public static bool Can(string option) => option is "SoundMaster" or "SoundBgm" or "SoundSe" or "SoundVoice" or "SoundEnv" or "SoundSystem" or "SoundPerform"
        or "SoundPlayer" or "SoundParty" or "SoundOther";

    public string? Heading(string slot) => running.TryGetValue(slot, out var fade) ? fade.End : null;
    public void Stop(string slot) => running.Remove(slot);

    public bool Start(string slot, string from, string to, int milliseconds, Action<string> write)
    {
        lengths.Remove(slot);
        if (!Begin(slot, from, to, milliseconds, write)) return false;
        lengths[slot] = Math.Min(milliseconds, Most);
        return true;
    }

    // False when this slot was not faded, so the caller writes it at once.
    public bool PutBack(string slot, string from, string to, Action<string> write)
    {
        running.Remove(slot);
        return lengths.Remove(slot, out var milliseconds) && Begin(slot, from, to, milliseconds, write);
    }

    private bool Begin(string slot, string from, string to, int milliseconds, Action<string> write)
    {
        if (milliseconds <= 0 || !Number(from, out var a) || !Number(to, out var b) || a == b) return false;
        running[slot] = new Fade { From = a, To = b, End = to.Trim(), Start = now, Length = TimeSpan.FromMilliseconds(Math.Min(milliseconds, Most)), Write = write };
        return true;
    }

    public void Tick(TimeSpan clock)
    {
        now = clock;
        if (running.Count == 0) return;
        foreach (var (slot, fade) in running.ToArray())
        {
            var part = (clock - fade.Start) / fade.Length;
            if (part >= 1)
            {
                running.Remove(slot);
                fade.Write(fade.End);
                continue;
            }
            if (clock < fade.Next) continue;
            fade.Next = clock + Step;
            var text = Math.Round(fade.From + (fade.To - fade.From) * Math.Max(0, part)).ToString(CultureInfo.InvariantCulture);
            if (text == fade.Last) continue;
            fade.Last = text;
            fade.Write(text);
        }
    }

    // Straight to the end, when Starflow is about to close.
    public void Finish()
    {
        foreach (var fade in running.Values.ToArray()) fade.Write(fade.End);
        running.Clear();
        lengths.Clear();
    }

    private static bool Number(string text, out double number) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
}
