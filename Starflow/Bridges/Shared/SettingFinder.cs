using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Starflow;

public sealed record FoundSetting(string Plugin, string Path, string Was, string Now);

public enum FindStep { Idle, Reading, Ready, Comparing, Done }

// Finds which saved setting you just changed: reads the files before, and again after. Works between Start and Stop only.
// Read only, and passwords and tokens are left out, as in PluginSettings. No Dalamud types, so it can be tested.
public sealed class SettingFinder(PluginSettings settings)
{
    public const int Max = 200;
    private const long TextMax = 80_000_000;
    // Plugins often save a moment after a change.
    private static readonly TimeSpan SaveTime = TimeSpan.FromSeconds(1.5);

    private readonly Dictionary<string, (string Plugin, string Prefix, DateTime Written, string Text)> before = new(StringComparer.OrdinalIgnoreCase);
    private volatile FindStep step;

    public FindStep Step => step;
    public IReadOnlyList<FoundSetting> Found { get; private set; } = [];

    public Task Start(IReadOnlyList<string> plugins)
    {
        if (step is FindStep.Reading or FindStep.Comparing) return Task.CompletedTask;
        step = FindStep.Reading;
        Found = [];
        return Task.Run(() =>
        {
            before.Clear();
            long total = 0;
            foreach (var plugin in plugins)
                foreach (var (file, prefix) in settings.Files(plugin))
                {
                    if ((total += file.Length) > TextMax) break;
                    try { before[file.FullName] = (plugin, prefix, file.LastWriteTimeUtc, PluginSettings.Text(file)); }
                    catch (IOException) { /* being saved right now */ }
                }
            step = FindStep.Ready;
        });
    }

    public Task Stop(TimeSpan? wait = null)
    {
        if (step != FindStep.Ready) return Task.CompletedTask;
        step = FindStep.Comparing;
        return Task.Run(async () =>
        {
            await Task.Delay(wait ?? SaveTime).ConfigureAwait(false);
            var found = new List<FoundSetting>();
            foreach (var (path, (plugin, prefix, written, text)) in before)
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.LastWriteTimeUtc == written) continue;
                try { found.AddRange(Compare(plugin, prefix, text, PluginSettings.Text(file))); }
                catch (Exception ex) when (ex is IOException or JsonException) { /* caught halfway through a save */ }
            }
            before.Clear();
            Found = found.Take(Max).ToList();
            step = FindStep.Done;
        });
    }

    public void Reset()
    {
        if (step is FindStep.Reading or FindStep.Comparing) return;
        before.Clear();
        Found = [];
        step = FindStep.Idle;
    }

    // Switches first, since that is what most settings are.
    public static List<FoundSetting> Compare(string plugin, string prefix, string was, string now)
    {
        var (old, current) = (Leaves(was, prefix), Leaves(now, prefix));
        return current.Where(p => old.GetValueOrDefault(p.Key) != p.Value)
            .Select(p => new FoundSetting(plugin, p.Key, old.GetValueOrDefault(p.Key) ?? string.Empty, p.Value))
            .OrderBy(f => f.Now is "true" or "false" ? 0 : 1).ToList();
    }

    private static Dictionary<string, string> Leaves(string text, string prefix)
    {
        var list = new List<KeyValuePair<string, string>>();
        PluginSettings.Leaves(text, prefix, list);
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, value) in list) all.TryAdd(path, value);
        return all;
    }
}
