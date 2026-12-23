using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Starflow;

// A value another plugin hands over, as text: turned into text, compared with what a card asks for, and typed back in.
public static class PluginValue
{
    private const int ListMax = 2000;
    private const int DepthMax = 4;
    private static readonly Regex Range = new(@"^(-?\d+(?:\.\d+)?)\s*-\s*(-?\d+(?:\.\d+)?)$", RegexOptions.CultureInvariant);

    public static string Text(object? value) => Text(value, 0);

    private static string Text(object? value, int depth)
    {
        if (depth > DepthMax) return "...";
        switch (value)
        {
            case null: return string.Empty;
            case string s: return s;
            case bool b: return b ? "true" : "false";
            case Enum e: return e.ToString();
            case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
        }
        // Json.NET objects list their parts when walked. Their own text is the JSON.
        if (value.GetType().Namespace == "Newtonsoft.Json.Linq") return value.ToString() ?? string.Empty;
        if (value is ITuple tuple)
        {
            var parts = new string[tuple.Length];
            for (var i = 0; i < tuple.Length; i++) parts[i] = Text(tuple[i], depth + 1);
            return string.Join(" / ", parts);
        }
        if (value is IDictionary map)
        {
            var parts = new List<string>();
            foreach (DictionaryEntry pair in map)
            {
                if (parts.Count >= ListMax) break;
                parts.Add($"{Text(pair.Key, depth + 1)}={Text(pair.Value, depth + 1)}");
            }
            return string.Join(", ", parts);
        }
        if (value is IEnumerable list)
        {
            var text = new StringBuilder();
            var count = 0;
            foreach (var item in list)
            {
                if (count >= ListMax) break;
                if (count++ > 0) text.Append(", ");
                text.Append(Text(item, depth + 1));
            }
            return text.ToString();
        }
        return Parts(value, depth);
    }

    // A plugin's own object: the text it gives itself, or its public parts as Name=value.
    private static string Parts(object value, int depth)
    {
        var type = value.GetType();
        if (type.GetMethod(nameof(ToString), Type.EmptyTypes)?.DeclaringType is { } from && from != typeof(object) && from != typeof(ValueType))
            return value.ToString() ?? string.Empty;
        var parts = new List<string>();
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public)) parts.Add($"{field.Name}={Text(field.GetValue(value), depth + 1)}");
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;
            try { parts.Add($"{property.Name}={Text(property.GetValue(value), depth + 1)}"); }
            catch (Exception) { /* a part that won't answer is left out */ }
        }
        return string.Join(", ", parts);
    }

    // Blank asks "is it on". Then on/off, >=4, <8, =1, !=2, 1-4, and words or a /regex/ as in every other text field.
    public static bool Matches(string? value, string? compare)
    {
        var have = (value ?? string.Empty).Trim();
        var want = (compare ?? string.Empty).Trim();
        if (want.Length == 0) return On(have);
        if (want.StartsWith("!=", StringComparison.Ordinal)) return !Same(have, want[2..].Trim());
        if (want.StartsWith(">=", StringComparison.Ordinal)) return Both(have, want[2..], out var a, out var b) && a >= b;
        if (want.StartsWith("<=", StringComparison.Ordinal)) return Both(have, want[2..], out var c, out var d) && c <= d;
        if (want.StartsWith('>')) return Both(have, want[1..], out var e, out var f) && e > f;
        if (want.StartsWith('<')) return Both(have, want[1..], out var g, out var h) && g < h;
        if (want.StartsWith('=')) return Same(have, want[1..].Trim());
        if (Number(have, out var now))
        {
            var range = Range.Match(want);
            if (range.Success && Number(range.Groups[1].Value, out var lo) && Number(range.Groups[2].Value, out var hi)) return now >= lo && now <= hi;
            if (Number(want, out var exact)) return now == exact;
        }
        if (Switch(want, out var on) && (Switch(have, out _) || Number(have, out _))) return On(have) == on;
        return Match.AnyTerm(have, want);
    }

    public static bool On(string value)
    {
        if (Switch(value, out var on)) return on;
        if (Number(value, out var number)) return number != 0;
        return value.Length > 0 && value is not ("null" or "none" or "None" or "[]" or "{}");
    }

    private static bool Same(string have, string want)
    {
        if (Both(have, want, out var a, out var b)) return a == b;
        if (Switch(have, out var x) && Switch(want, out var y)) return x == y;
        return have.Equals(want, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Both(string left, string right, out double a, out double b)
    {
        b = 0;
        return Number(left, out a) && Number(right, out b);
    }

    private static bool Number(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    public static bool Switch(string text, out bool on)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case "true" or "on" or "yes": on = true; return true;
            case "false" or "off" or "no": on = false; return true;
            default: on = false; return false;
        }
    }

    // Types a person can fill in on a card. Anything else is left out of the pickers' callable list.
    public static bool Typeable(Type type)
    {
        var core = Nullable.GetUnderlyingType(type) ?? type;
        return core == typeof(string) || core == typeof(bool) || core == typeof(Guid) || core == typeof(decimal)
            || (core.IsPrimitive && core != typeof(IntPtr) && core != typeof(UIntPtr));
    }

    // Text from a card, as the type the function takes. Choices are an enum's names.
    public static bool TryParse(Type type, string? text, IReadOnlyDictionary<string, long>? choices, out object? value, out string error)
    {
        value = null;
        error = string.Empty;
        var raw = text ?? string.Empty;
        var core = Nullable.GetUnderlyingType(type);
        if (core is not null && raw.Trim().Length == 0) return true;
        core ??= type;
        if (core == typeof(string)) { value = raw; return true; }
        raw = raw.Trim();
        if (choices is not null)
        {
            foreach (var (name, number) in choices)
            {
                if (name.Equals(raw, StringComparison.OrdinalIgnoreCase)) raw = number.ToString(CultureInfo.InvariantCulture);
            }
        }
        if (core == typeof(bool))
        {
            if (Switch(raw, out var on)) { value = on; return true; }
            if (raw is "1" or "0") { value = raw == "1"; return true; }
            error = $"\"{raw}\" is not on or off";
            return false;
        }
        if (core == typeof(Guid))
        {
            if (Guid.TryParse(raw, out var id)) { value = id; return true; }
            error = $"\"{raw}\" is not an id";
            return false;
        }
        if (core == typeof(char))
        {
            if (raw.Length == 1) { value = raw[0]; return true; }
            error = "needs one character";
            return false;
        }
        try
        {
            value = Convert.ChangeType(raw, core, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception)
        {
            error = raw.Length == 0 ? "needs a number" : $"\"{raw}\" is not a number that fits";
            return false;
        }
    }

    // Arguments sit in the card's Extra, one per line.
    public static string[] SplitArgs(string? extra, int count)
    {
        var parts = (extra ?? string.Empty).Split('\n');
        var args = new string[count];
        for (var i = 0; i < count; i++) args[i] = i < parts.Length ? parts[i] : string.Empty;
        return args;
    }

    public static string JoinArgs(IEnumerable<string> args)
    {
        var list = new List<string>();
        foreach (var arg in args) list.Add((arg ?? string.Empty).Replace('\n', ' '));
        return string.Join('\n', list);
    }
}
