using System;
using System.IO;
using System.Text.Json;

namespace Starflow;

// Whether one of Dalamud's plugin collections is on. Dalamud has no function for that, so this reads its saved settings.
// Only reads. No Dalamud types, so it can be tested.
public static class PluginCollections
{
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
