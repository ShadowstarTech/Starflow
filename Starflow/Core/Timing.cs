using System;
using System.Globalization;

namespace Starflow;

// Lengths of time in words: "1.25 sec", "2 min 30 sec", "1 hr 5 min". Every time a player reads goes through here.
public static class Timing
{
    public static string Say(double seconds)
    {
        // To the millisecond, which is as fine as a card keeps.
        var left = Math.Round((decimal)Math.Clamp(seconds, 0, 1e9), 3);
        var hours = (int)(left / 3600);
        var minutes = (int)(left % 3600 / 60);
        var rest = left % 60;
        var text = hours > 0 ? $"{hours} hr" : string.Empty;
        if (minutes > 0) text += $" {minutes} min";
        if (rest > 0 || text.Length == 0) text += $" {rest.ToString("0.###", CultureInfo.InvariantCulture)} sec";
        return text.Trim();
    }

    public static string SayMs(int milliseconds) => Say(milliseconds / 1000.0);
}
