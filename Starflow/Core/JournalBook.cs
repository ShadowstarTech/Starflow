using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Starflow;

public sealed record JournalLine(DateTime At, string Page, string Text);

// The journal file: one line each, with the time, the page, and the text between tabs. No Dalamud types, so it can be tested.
public static class JournalBook
{
    public const string Usual = "Journal";
    public const int PageMax = 40, TextMax = 500, Most = 5000;
    private const string Stamp = "yyyy-MM-dd HH:mm:ss";

    public static string PageOf(Card card) => Clean(card.Option, PageMax) is { Length: > 0 } page ? page : Usual;

    public static string Clean(string? text, int max)
    {
        var plain = new string((text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return plain.Length <= max ? plain : plain[..(char.IsHighSurrogate(plain[max - 1]) ? max - 1 : max)].TrimEnd();
    }

    public static string Write(JournalLine line) => string.Join('\t', line.At.ToString(Stamp, CultureInfo.InvariantCulture), Clean(line.Page, PageMax), Clean(line.Text, TextMax));

    // A line that was edited by hand into something else is skipped.
    public static JournalLine? Read(string line) =>
        line.Split('\t', 3) is { Length: 3 } bits && DateTime.TryParseExact(bits[0], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? new(at, bits[1], bits[2]) : null;

    public static IEnumerable<JournalLine> Find(IEnumerable<JournalLine> lines, string page, string search) =>
        lines.Where(l => (page.Length == 0 || l.Page.Equals(page, StringComparison.OrdinalIgnoreCase))
            && (search.Length == 0 || l.Text.Contains(search, StringComparison.OrdinalIgnoreCase) || l.Page.Contains(search, StringComparison.OrdinalIgnoreCase)));
}
