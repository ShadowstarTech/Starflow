using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Starflow;

// One remembered value. Who is a character (First Last@World), or blank for every character.
public sealed class SavedValue
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Who { get; set; } = string.Empty;
    // The flow that set it, or blank when you typed it.
    public string By { get; set; } = string.Empty;
    public DateTime At { get; set; }
    // What Value stands for, when the words alone are not enough. The Moodles savestate keeps its ids here.
    public string Data { get; set; } = string.Empty;
}

// What a Set Value card does with its value. The number is saved on the card, so keep the order.
public enum SaveHow
{
    Text,
    Add,
    Ask,
    Setting,
    Clear,
}

// Values a flow keeps for later: {v:name} in any text, and the Saved Value card. They outlast logging out and
// closing the game. No Dalamud types, so it can be tested.
public static class SavedValues
{
    public const string Prefix = "v:";
    public const int NameMax = 24;
    private const int ValueMax = 1000;
    private const int Max = 500;

    public static readonly string[] HowNames = ["Set to This Text", "Add to the Number", "Ask a Plugin", "Read a Plugin's Setting", "Clear It"];

    private static readonly Regex Odd = new("[^a-z0-9_]+", RegexOptions.CultureInvariant);

    public static SaveHow How(Card card) => card.Number is >= 0 and <= (int)SaveHow.Clear ? (SaveHow)card.Number : SaveHow.Text;

    // Only these read something that changes by itself, so only these can be kept up to date.
    public static bool CanFollow(SaveHow how) => how is SaveHow.Text or SaveHow.Ask or SaveHow.Setting;

    // "Battery Level" is battery_level, so the token reads the same however the name was typed.
    public static string Clean(string? name)
    {
        var text = Odd.Replace((name ?? string.Empty).Trim().ToLowerInvariant(), "_").Trim('_');
        return text.Length <= NameMax ? text : text[..NameMax].TrimEnd('_');
    }

    public static string Token(string? name) => "{" + Prefix + Clean(name) + "}";

    // This character's own value first, then the one for every character.
    public static SavedValue? Find(IEnumerable<SavedValue> list, string? name, string who)
    {
        var key = Clean(name);
        SavedValue? shared = null;
        foreach (var value in list)
        {
            if (value.Name != key) continue;
            if (value.Who.Length == 0) shared = value;
            else if (value.Who.Equals(who, StringComparison.OrdinalIgnoreCase)) return value;
        }
        return shared;
    }

    // True when something changed and is worth saving.
    public static bool Set(List<SavedValue> list, string? name, string value, string who, string by, DateTime now, string data = "")
    {
        var key = Clean(name);
        if (key.Length == 0) return false;
        value = value.Replace("\r", string.Empty).Replace('\n', ' ').Trim();
        if (value.Length > ValueMax) value = value[..ValueMax];
        var kept = list.Find(v => v.Name == key && v.Who.Equals(who, StringComparison.OrdinalIgnoreCase));
        if (kept is null)
        {
            if (list.Count >= Max) return false;
            list.Add(kept = new SavedValue { Name = key, Who = who });
        }
        else if (kept.Value == value && kept.Data == data) return false;
        (kept.Value, kept.Data, kept.By, kept.At) = (value, data, by, now);
        return true;
    }

    public static bool Clear(List<SavedValue> list, string? name, string who)
    {
        var key = Clean(name);
        return list.RemoveAll(v => v.Name == key && v.Who.Equals(who, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    // 3 and "2" make 5. A value that is not a number yet counts from 0. Blank adds 1.
    public static bool Add(string? have, string? add, out string sum)
    {
        sum = string.Empty;
        var step = 1m;
        if (!string.IsNullOrWhiteSpace(add) && !Number(add, out step)) return false;
        Number(have, out var from);
        try { sum = (from + step).ToString("0.####", CultureInfo.InvariantCulture); }
        catch (OverflowException) { return false; }
        return true;
    }

    private static bool Number(string? text, out decimal number) =>
        decimal.TryParse((text ?? string.Empty).Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out number);
}
