using System;
using System.Globalization;

namespace Starflow;

// ">=10", "<50%", or "5-12" as something you pick instead of type. Match.Number is what checks it.
// No Dalamud types, so it can be tested.
public sealed record NumberRule(string Way, int A, int B = 0, bool Percent = false)
{
    public const string Least = "least";
    public const string Between = "between";

    public static readonly string[] Ways = [Least, "most", "is", Between, "over", "under", "not"];
    public static readonly string[] WayNames = ["At Least", "At Most", "Exactly", "Between", "More Than", "Less Than", "Anything But"];

    // Null when it isn't a number to compare with.
    public static NumberRule? Parse(string? text)
    {
        var rest = (text ?? string.Empty).Trim();
        var percent = rest.Contains('%');
        if (percent) rest = rest.Replace("%", string.Empty).Trim();
        foreach (var (sign, way) in new[] { (">=", Least), ("<=", "most"), ("!=", "not"), (">", "over"), ("<", "under"), ("=", "is") })
        {
            if (rest.StartsWith(sign, StringComparison.Ordinal)) return Read(rest[sign.Length..], out var n) ? new(way, n, 0, percent) : null;
        }
        var dash = rest.IndexOf('-', StringComparison.Ordinal);
        if (dash > 0) return Read(rest[..dash], out var a) && Read(rest[(dash + 1)..], out var b) ? new(Between, a, b, percent) : null;
        return Read(rest, out var one) ? new("is", one, 0, percent) : null;
    }

    public string Write()
    {
        var unit = Percent ? "%" : string.Empty;
        return Way switch
        {
            Between => $"{A}-{B}{unit}",
            "most" => $"<={A}{unit}",
            "over" => $">{A}{unit}",
            "under" => $"<{A}{unit}",
            "not" => $"!={A}{unit}",
            "is" => $"={A}{unit}",
            _ => $">={A}{unit}",
        };
    }

    // The same rule another way round, with a second number that makes sense when it needs one.
    public NumberRule As(string way) => this with { Way = way, B = way == Between && B < A ? A : B };

    // For the card: "10 or More", "5 to 12", "Under 50%". Anything else is shown as it was typed.
    public static string Say(string? text)
    {
        if (Parse(text) is not { } r) return (text ?? string.Empty).Trim();
        var unit = r.Percent ? "%" : string.Empty;
        return r.Way switch
        {
            Between => $"{Math.Min(r.A, r.B)} to {Math.Max(r.A, r.B)}{unit}",
            "most" => $"{r.A}{unit} or Less",
            "over" => $"Over {r.A}{unit}",
            "under" => $"Under {r.A}{unit}",
            "not" => $"Not {r.A}{unit}",
            "is" => $"{r.A}{unit}",
            _ => $"{r.A}{unit} or More",
        };
    }

    private static bool Read(string text, out int n) => int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n);
}
