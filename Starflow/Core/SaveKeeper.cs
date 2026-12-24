using System;

namespace Starflow;

public enum SaveState { Saved, Waiting, Failed }

// Writes the settings a moment after the last change, checks what reached the disk, and tries again if it didn't work.
// write gets a mark to put in the file. check looks for it there, and says what is wrong or null.
// No Dalamud types, so it can be tested.
public sealed class SaveKeeper(Action<long> write, Func<long, string?> check)
{
    // Quiet time after a change, so typing a word is one write. A long stretch of typing still saves along the way.
    public const double Settle = 0.5;
    public const double Longest = 5;
    private static readonly double[] Retries = [3, 5, 10, 30];

    private double firstChange;
    private double lastChange;
    private double retryAt;
    private int failures;
    private bool pending;
    private long mark;

    public static double Now => Environment.TickCount64 / 1000.0;

    public SaveState State => failures > 0 ? SaveState.Failed : pending ? SaveState.Waiting : SaveState.Saved;
    public string Error { get; private set; } = string.Empty;
    // When the file was last written and checked, or null when nothing has been saved since loading.
    public DateTime? At { get; private set; }

    public void Changed(double now)
    {
        if (!pending) firstChange = now;
        pending = true;
        lastChange = now;
    }

    public void Tick(double now)
    {
        if (!pending) return;
        var due = failures > 0 ? now >= retryAt : now - lastChange >= Settle || now - firstChange >= Longest;
        if (due) Write(now);
    }

    // For leaving: whatever is still waiting goes out now.
    public void Flush(double now)
    {
        if (pending) Write(now);
    }

    public void Write(double now)
    {
        mark = Math.Max(mark + 1, DateTime.UtcNow.Ticks);
        string? wrong;
        try
        {
            write(mark);
            wrong = check(mark);
        }
        catch (Exception ex)
        {
            wrong = ex.GetBaseException().Message;
        }

        if (wrong is null)
        {
            pending = false;
            failures = 0;
            Error = string.Empty;
            At = DateTime.Now;
            return;
        }
        pending = true;
        Error = wrong;
        retryAt = now + Retries[Math.Min(failures, Retries.Length - 1)];
        failures++;
    }
}
