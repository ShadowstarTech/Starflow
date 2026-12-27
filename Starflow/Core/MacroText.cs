using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Starflow;

// Turns the text of a game macro into cards: a Command card for each line, and Wait cards for its pauses.
// No Dalamud types, so it can be tested.
public static partial class MacroText
{
    private const int LinesMax = 45;

    [GeneratedRegex(@"\s*<wait\.(\d+(?:\.\d+)?)>", RegexOptions.IgnoreCase)]
    private static partial Regex Pause();

    public static bool Looks(string? text) => (text ?? string.Empty).TrimStart().StartsWith('/');

    // left is how many lines were left out: ones only a macro can use, and ones without a command, which the game would say out loud.
    public static List<Card> Read(string? text, Section section, out int left)
    {
        left = 0;
        var cards = new List<Card>();
        foreach (var raw in (text ?? string.Empty).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var wait = 0d;
            foreach (System.Text.RegularExpressions.Match pause in Pause().Matches(line)) wait += Seconds(pause.Groups[1].Value);
            line = Pause().Replace(line, string.Empty).Trim();
            var word = line.Split(' ', 2)[0].ToLowerInvariant();
            if (word == "/wait") wait += line.Length > 5 ? Seconds(line[5..].Trim()) : 1;
            else if (!line.StartsWith('/') || word is "/micon" or "/macroicon" or "/mlock" or "/macrolock" or "/merror" or "/macroerror" or "/mcancel" or "/macrocancel" || cards.Count >= LinesMax) left++;
            else cards.Add(new Card { Section = section, Type = CardType.Command, Value = line });
            if (wait <= 0) continue;
            var milliseconds = (int)(Math.Min(wait, 60) * 1000);
            if (cards.Count > 0 && cards[^1].Type == CardType.Wait) cards[^1].WaitMs += milliseconds;
            else cards.Add(new Card { Section = section, Type = CardType.Wait, WaitMs = milliseconds });
        }
        if (cards.Count > 0 && cards[^1].Type == CardType.Wait) cards.RemoveAt(cards.Count - 1);
        return cards;
    }

    private static double Seconds(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number > 0 ? number : 0;
}
