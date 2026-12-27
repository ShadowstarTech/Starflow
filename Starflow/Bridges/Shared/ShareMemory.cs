using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Starflow;

public sealed record Remembered(string Name, IpcKind Kind, string Signature);

// What each plugin shared the last time it was on, so a flow can be set up while it is off. Names only, no answers.
// No Dalamud types, so it can be tested.
public sealed class ShareMemory(string file)
{
    private Dictionary<string, List<Remembered>> plugins = new(StringComparer.OrdinalIgnoreCase);
    private bool changed;

    public static ShareMemory Load(string file)
    {
        var memory = new ShareMemory(file);
        try
        {
            if (File.Exists(file) && JsonSerializer.Deserialize<Dictionary<string, List<Remembered>>>(File.ReadAllText(file)) is { } saved)
                memory.plugins = new Dictionary<string, List<Remembered>>(saved, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { /* it fills up again */ }
        return memory;
    }

    public IReadOnlyList<Remembered> Of(string plugin) => plugins.GetValueOrDefault(plugin) ?? [];

    public void Keep(string plugin, IEnumerable<Remembered> shared)
    {
        var now = shared.ToList();
        if (now.Count == 0 || (plugins.TryGetValue(plugin, out var before) && before.SequenceEqual(now))) return;
        plugins[plugin] = now;
        changed = true;
    }

    public void Save()
    {
        if (!changed) return;
        changed = false;
        try { File.WriteAllText(file, JsonSerializer.Serialize(plugins)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* only a memory aid */ }
    }

    // The file doesn't say which of the three it is, so the name and the answer have to.
    public static Remembered FromFile(string name, IpcShape shape)
    {
        var kind = shape.Answers != typeof(object) ? IpcKind.Function : IpcNames.LooksCalled(name) ? IpcKind.Action : IpcKind.Event;
        var sends = "(" + string.Join(", ", shape.Sends.Select(IpcBook.TypeName)) + ")";
        return new Remembered(name, kind, kind == IpcKind.Function ? $"{sends} -> {IpcBook.TypeName(shape.Answers)}" : sends);
    }
}
