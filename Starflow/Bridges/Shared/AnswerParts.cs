using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Starflow;

// The pieces inside an answer that holds several: a list, named values, or JSON. Each has a path, such as Name or 0/Name,
// written the way saved settings are. No Dalamud types, so it can be tested.
public static class AnswerParts
{
    public const int ShownMax = 500;
    private const int WalkMax = 20000;
    private const int DepthMax = 6;

    // Empty when the answer is one plain value.
    public static List<KeyValuePair<string, string>> Of(object? value, int max = ShownMax)
    {
        var list = new List<KeyValuePair<string, string>>();
        if (value is string text) Json(text, string.Empty, list);
        else if (value is not (null or IFormattable or bool or char)) Walk(value, string.Empty, 0, max, list);
        if (list.Count > max) list.RemoveRange(max, list.Count - max);
        return list;
    }

    // One piece, or null when the answer has no such piece.
    public static string? One(object? value, string? path)
    {
        var want = (path ?? string.Empty).Trim();
        if (want.Length == 0) return PluginValue.Text(value);
        foreach (var (at, text) in Of(value, WalkMax))
            if (at.Equals(want, StringComparison.OrdinalIgnoreCase)) return text;
        return null;
    }

    private static bool Json(string text, string path, List<KeyValuePair<string, string>> into)
    {
        var clean = text.AsSpan().Trim();
        if (clean.Length < 2 || !((clean[0] == '{' && clean[^1] == '}') || (clean[0] == '[' && clean[^1] == ']'))) return false;
        try { PluginSettings.Leaves(text, path, into); return true; }
        catch (JsonException) { return false; }
    }

    private static void Walk(object? value, string path, int depth, int max, List<KeyValuePair<string, string>> into)
    {
        if (into.Count >= max || depth > DepthMax) return;
        switch (value)
        {
            case null or bool or char or IFormattable: Add(PluginValue.Text(value)); return;
            case string text: if (!Json(text, Under(), into)) Add(text); return;
            case ITuple tuple:
                for (var i = 0; i < tuple.Length; i++) Step(i.ToString(), tuple[i]);
                return;
            case IDictionary map:
                Step(LiveValues.Count, map.Count);
                foreach (DictionaryEntry pair in map) Step(PluginValue.Text(pair.Key), pair.Value);
                return;
        }
        // Json.NET's objects say what they hold as JSON.
        if (value.GetType().Namespace == "Newtonsoft.Json.Linq") { if (!Json(value.ToString() ?? string.Empty, Under(), into)) Add(value.ToString() ?? string.Empty); return; }
        if (value is IEnumerable list)
        {
            var index = 0;
            foreach (var item in list) { if (into.Count >= max) return; Step((index++).ToString(), item); }
            Step(LiveValues.Count, index);
            return;
        }
        var type = value.GetType();
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public)) Step(field.Name, field.GetValue(value));
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;
            object? part;
            try { part = property.GetValue(value); }
            catch (Exception) { continue; }
            Step(property.Name, part);
        }
        return;

        string Under() => path.Length == 0 ? string.Empty : path + "/";
        void Add(string text) { if (!PluginSettings.IsSecret(text)) into.Add(new(path, text)); }
        void Step(string name, object? part)
        {
            if (into.Count < max && !PluginSettings.IsPrivate(name)) Walk(part, Under() + name.Replace('/', '_'), depth + 1, max, into);
        }
    }
}
