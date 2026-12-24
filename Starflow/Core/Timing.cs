using System;
using System.Globalization;

namespace Starflow;

// Lengths of time in words: "0.5 sec", "2 min 30 sec", "1 hr 5 min". Every time a player reads goes through here.
public static class Timing
{
    public static string Say(double seconds)
    {
        seconds = Math.Max(0, seconds);
        if (seconds < 59.995) return seconds.ToString("0.##", CultureInfo.InvariantCulture) + " sec";
        var whole = TimeSpan.FromSeconds(Math.Round(seconds));
        var hours = (int)whole.TotalHours;
        var text = hours > 0 ? $"{hours} hr" : string.Empty;
        if (whole.Minutes > 0) text += $" {whole.Minutes} min";
        if (whole.Seconds > 0) text += $" {whole.Seconds} sec";
        return text.Trim();
    }

    public static string SayMs(int milliseconds) => Say(milliseconds / 1000.0);
}
