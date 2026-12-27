using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace Starflow;

// Whether one of Dalamud's plugin collections is on. Dalamud has no function for that, so this looks at its own list, and
// at its saved settings when that can't be read. The two can differ: a collection set to start off is still saved as on.
// Only reads. No Dalamud types, so it can be tested.
public static class PluginCollections
{
    // Every collection and whether it is on right now, from Dalamud's list of them. Null when that can't be read.
    public static IReadOnlyList<(string Name, bool On)>? Live(object? manager)
    {
        if (Part(manager, "Profiles") is not IEnumerable all) return null;
        var list = new List<(string Name, bool On)>();
        foreach (var one in all)
        {
            // The one that holds every plugin without a collection of its own.
            if (Part(one, "IsDefaultProfile") is true) continue;
            if (Part(one, "Name") is not string name || Part(one, "IsEnabled") is not bool on) return null;
            list.Add((name, on));
        }
        return list;
    }

    private static object? Part(object? of, string property) =>
        of?.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(of);

    // What is saved, which is not always what is on.
    public static bool? IsOn(string? folder, string name)
    {
        if (folder is null || name.Length == 0) return null;
        try
        {
            var file = Path.Combine(folder, "dalamudConfig.json");
            if (!File.Exists(file)) return null;
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var doc = JsonDocument.Parse(stream);
            return Find(doc.RootElement, name);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // SavedProfiles holds { "n": name, "e": on }. Dalamud matches the name exactly, so this does too.
    private static bool? Find(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("SavedProfiles", out var list)) return null;
        if (list.ValueKind == JsonValueKind.Object && list.TryGetProperty("$values", out var inner)) list = inner;
        if (list.ValueKind != JsonValueKind.Array) return null;
        foreach (var one in list.EnumerateArray())
        {
            if (one.ValueKind != JsonValueKind.Object || !one.TryGetProperty("n", out var called) || called.ValueKind != JsonValueKind.String || called.GetString() != name) continue;
            return one.TryGetProperty("e", out var on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False ? on.GetBoolean() : null;
        }
        return null;
    }
}
