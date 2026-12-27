using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Starflow;

// What each plugin's own file says it shares. Read in the background, once for each version, and only when a card or a window asks.
internal static partial class Bridges
{
    private static readonly ConcurrentDictionary<string, IpcShape> shapes = new(StringComparer.Ordinal);
    private static readonly HashSet<string> shapesRead = new(StringComparer.OrdinalIgnoreCase);
    private static volatile bool readingShapes;
    // The plugin list this was last done for. Many events can ask in a row.
    private static IReadOnlyList<PluginInfo>? shapesFor;

    public static bool ReadingShapes => readingShapes;

    // What an event sends, or null when that isn't known. Asking for one starts the reading.
    private static IpcShape? ShapeOf(string name)
    {
        if (EventNames.Find(name) is { Sends: { } sends } known) return new IpcShape(known.Plugin, sends, typeof(object));
        if (shapes.TryGetValue(name, out var shape)) return shape;
        ReadShapes();
        return null;
    }

    // Everything that is on, plus the one asked for.
    public static void ReadShapes(PluginInfo? also = null)
    {
        if (readingShapes) return;
        var plugins = Plugins();
        if (also is null && ReferenceEquals(plugins, shapesFor)) return;
        shapesFor = plugins;
        var todo = new List<(string Name, string Version)>();
        foreach (var plugin in plugins)
            if ((plugin.Loaded || plugin == also) && shapesRead.Add($"{plugin.InternalName}|{plugin.Version}")) todo.Add((plugin.InternalName, plugin.Version));
        if (todo.Count == 0 || Plugin.PluginInterface.ConfigFile.Directory?.Parent is not { } root) return;
        readingShapes = true;
        Task.Run(() =>
        {
            var found = false;
            try
            {
                foreach (var (name, version) in todo)
                {
                    try
                    {
                        if (FileOf(root.FullName, name, version) is not { } file) continue;
                        foreach (var (shared, shape) in IpcShapes.Read(file, name)) { shapes[shared] = shape; found = true; }
                    }
                    catch (Exception ex) { Plugin.Log.Verbose(ex, "Could not read what {Plugin} shares", name); }
                }
            }
            finally { readingShapes = false; }
            // Flows that wait for one of these can listen now.
            if (found) PluginsMoved();
        });
    }

    private static string? FileOf(string root, string name, string version)
    {
        var folder = new DirectoryInfo(Path.Combine(root, "installedPlugins", name));
        if (!folder.Exists) return null;
        var file = name + ".dll";
        var exact = Path.Combine(folder.FullName, version, file);
        return File.Exists(exact) ? exact
            : folder.EnumerateDirectories().OrderByDescending(d => d.LastWriteTimeUtc).Select(d => Path.Combine(d.FullName, file)).FirstOrDefault(File.Exists);
    }

    // ---------- plugins that are off ----------

    private static ShareMemory? memory;

    // What plugins shared the last time they ran, kept in Starflow's own folder.
    public static ShareMemory Memory => memory ??= ShareMemory.Load(Path.Combine(Plugin.PluginInterface.ConfigDirectory.FullName, "shared.json"));

    // Called when a window opens or Refresh is pressed.
    public static void RememberShares()
    {
        foreach (var group in Shared.All().Where(e => e.Known).Select(e => (Entry: e, Owner: OwnerOf(e))).Where(e => e.Owner is { Loaded: true }).GroupBy(e => e.Owner!))
            Memory.Keep(group.Key.InternalName, group.Select(g => new Remembered(g.Entry.Name, g.Entry.Kind, g.Entry.Signature)));
        Memory.Save();
    }

    // For one that is off: what it shared the last time, or else what its file says.
    public static IReadOnlyList<Remembered> SharedBefore(PluginInfo plugin)
    {
        if (Memory.Of(plugin.InternalName) is { Count: > 0 } known) return known;
        ReadShapes(plugin);
        return shapes.Where(s => s.Value.Plugin.Equals(plugin.InternalName, StringComparison.OrdinalIgnoreCase)).OrderBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .Select(s => ShareMemory.FromFile(s.Key, s.Value)).ToList();
    }
}
