using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Starflow;

// A title over your name. Colors are 0 to 1 each, or null for the usual one.
public sealed record TitleLook(string Text, Vector3? Color, Vector3? Glow, bool Above);

// The Custom Title card: drawn by Starflow, or handed to Honorific. No Dalamud types, so it can be tested.
public static class Titles
{
    public const string Own = "own", Honorific = "honorific";
    public static readonly string[] Keys = [Own, Honorific];
    public static readonly string[] Names = ["Starflow (Only You See It)", "Honorific"];
    // Honorific leaves out anything longer.
    public const int Max = 32;

    public static bool ByHonorific(Card card) => (card.Option ?? string.Empty).Trim().Equals(Honorific, StringComparison.OrdinalIgnoreCase);

    public static string Slot(Card card) => ByHonorific(card) ? "title:honorific" : "title";

    public static string Clean(string? text)
    {
        var plain = new string((text ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (plain.Length <= Max) return plain;
        // Not through the middle of a symbol that takes two.
        return plain[..(char.IsHighSurrogate(plain[Max - 1]) ? Max - 1 : Max)].TrimEnd();
    }

    public static TitleLook Of(Card card, World world)
    {
        var (color, glow) = Colors(card.Extra);
        return new TitleLook(Clean(Tokens.Fill(card.Value, world)), color, glow, card.Flag);
    }

    // Extra is "RRGGBB|RRGGBB", the text and then its glow. Either can be blank.
    public static (Vector3? Color, Vector3? Glow) Colors(string? extra)
    {
        var parts = (extra ?? string.Empty).Split('|');
        return (Read(parts[0]), parts.Length > 1 ? Read(parts[1]) : null);
    }

    public static string Pack(Vector3? color, Vector3? glow) => color is null && glow is null ? string.Empty : $"{Hex(color)}|{Hex(glow)}";

    private static Vector3? Read(string text) =>
        text.Trim() is { Length: 6 } hex && int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)
            ? new Vector3(rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255) / 255f : null;

    private static string Hex(Vector3? color)
    {
        if (color is not { } c) return string.Empty;
        static int Byte(float part) => (int)MathF.Round(Math.Clamp(part, 0, 1) * 255);
        return $"{Byte(c.X):X2}{Byte(c.Y):X2}{Byte(c.Z):X2}";
    }

    // What to put back later: the look that was there, or blank for none.
    public static string Keep(TitleLook? look) => look is null ? string.Empty : $"{(look.Above ? "above" : "below")}|{Pack(look.Color, look.Glow).PadRight(1, '|')}\n{look.Text}";

    public static TitleLook? Kept(string original)
    {
        var parts = (original ?? string.Empty).Split('\n', 2);
        if (parts.Length < 2 || parts[1].Length == 0) return null;
        var how = parts[0].Split('|', 2);
        var (color, glow) = Colors(how.Length > 1 ? how[1] : string.Empty);
        return new TitleLook(parts[1], color, glow, how[0] == "above");
    }

    // The way Honorific's own SetCharacterTitle takes one.
    public static string ToHonorific(TitleLook look)
    {
        var json = new JsonObject { ["Title"] = look.Text, ["IsPrefix"] = look.Above };
        static JsonObject Rgb(Vector3 c) => new() { ["X"] = c.X, ["Y"] = c.Y, ["Z"] = c.Z };
        if (look.Color is { } color) json["Color"] = Rgb(color);
        if (look.Glow is { } glow) json["Glow"] = Rgb(glow);
        return json.ToJsonString();
    }

    // The words in what Honorific answers, or blank.
    public static string FromHonorific(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? string.Empty : JsonNode.Parse(json)?["Title"]?.GetValue<string>() ?? string.Empty;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
