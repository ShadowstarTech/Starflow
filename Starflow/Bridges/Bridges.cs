using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Dalamud.Plugin.Ipc.Exceptions;

namespace Starflow;

// Other plugins: loaded checks, plugin collections, one plugin on or off. One file per plugin beside this one.
internal static partial class Bridges
{
    private const string Source = "Starflow";
    private const int Key = 0x464C4F31;

    public static bool PluginLoaded(string name) => FindPlugin(name) is { Loaded: true };

    // What Starflow last asked for, by plugin or collection. Dalamud switches them a moment later, so until then this
    // is the better answer to "is it on".
    private static readonly Dictionary<string, (bool On, long At)> asked = new(StringComparer.OrdinalIgnoreCase);

    private static bool? Asked(string key) => asked.TryGetValue(key, out var last) && Environment.TickCount64 - last.At < 15000 ? last.On : null;

    public static bool? PluginOn(string name) => Asked("plugin:" + name.Trim()) ?? FindPlugin(name)?.Loaded;

    // Your plugin collections and whether each is on. Null when Dalamud's list can't be read.
    public static IReadOnlyList<(string Name, bool On)>? PluginSets()
    {
        try { return PluginCollections.Live(DalamudService("Dalamud.Plugin.Internal.Profiles.ProfileManager")); }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "The plugin collections could not be read");
            return null;
        }
    }

    // On, off, or null when that isn't known for sure. Dalamud matches the name exactly, so this does too.
    public static bool? CollectionOn(string name)
    {
        return Asked("collection:" + name.Trim()) ?? CollectionNow(name);
    }

    public static bool? CollectionNow(string name)
    {
        foreach (var (called, on) in PluginSets() ?? [])
            if (called == name.Trim()) return on;
        return null;
    }

    // The best guess at how it was, for putting it back.
    public static bool? CollectionWas(string name) =>
        CollectionOn(name) ?? PluginCollections.IsOn(Plugin.PluginInterface.ConfigFile.Directory?.Parent?.FullName, name.Trim());

    // Back to how it was: "on" or "off", then "temp" or "saved" for a plugin, then the name as Dalamud knows it.
    public static bool PutBackSwitch(string key, string original, out string error)
    {
        error = string.Empty;
        var bits = original.Split('|', 3);
        if (bits.Length < 3)
        {
            error = "How it was before is not known.";
            return false;
        }
        var on = bits[0] == "on";
        if (key.StartsWith("collection:", StringComparison.Ordinal)) return CollectionOn(bits[2]) == on || SetCollection(bits[2], on, out error);
        return PluginOn(bits[2]) == on || SetPlugin(bits[2], on, bits[1] == "temp", out error);
    }

    public static bool SetCollection(string profile, bool enable, out string error)
    {
        var name = (profile ?? string.Empty).Trim();
        error = string.Empty;
        if (name.Length == 0)
        {
            error = "No collection name.";
            return false;
        }
        var primary = enable ? "/xlenablecollection" : "/xldisablecollection";
        var legacy = enable ? "/xlenableprofile" : "/xldisableprofile";
        if (!Dispatch(primary, legacy, name, out error)) return false;
        asked["collection:" + name] = (enable, Environment.TickCount64);
        return true;
    }

    public static bool SetPlugin(string pluginName, bool enable, bool temporary, out string error)
    {
        var name = (pluginName ?? string.Empty).Trim();
        error = string.Empty;
        if (name.Length == 0)
        {
            error = "No plugin name.";
            return false;
        }
        var primary = temporary
            ? enable ? "/xlenableplugintemp" : "/xldisableplugintemp"
            : enable ? "/xlenableplugin" : "/xldisableplugin";
        if (!Dispatch(primary, primary, name, out error)) return false;
        asked["plugin:" + name] = (enable, Environment.TickCount64);
        return true;
    }

    private static bool Dispatch(string primary, string legacy, string name, out string error)
    {
        error = string.Empty;
        var quoted = name.Contains(' ') ? $"\"{name}\"" : name;
        var head = CommandRegistered(primary) ? primary : legacy;
        if (!CommandRegistered(head))
        {
            error = $"{head} is not registered in this Dalamud.";
            return false;
        }
        if (Plugin.CommandManager.ProcessCommand(head + " " + quoted)) return true;
        error = $"{head} refused {name}. Dalamud may refuse a plugin that sits in more than one collection.";
        return false;
    }

    private static bool CommandRegistered(string command)
    {
        foreach (var pair in Plugin.CommandManager.Commands)
        {
            if (pair.Key.Equals(command, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
