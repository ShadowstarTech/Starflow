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

    public static bool PluginLoaded(string name)
    {
        var text = (name ?? string.Empty).Trim();
        if (text.Length == 0) return false;
        try
        {
            foreach (var plugin in Plugin.PluginInterface.InstalledPlugins)
            {
                if (!plugin.IsLoaded) continue;
                if (plugin.InternalName.Equals(text, StringComparison.OrdinalIgnoreCase)
                    || plugin.Name.Equals(text, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Plugin list failed");
        }
        return false;
    }

    public static IReadOnlyList<string> PluginNames()
    {
        try
        {
            return Plugin.PluginInterface.InstalledPlugins
                .Select(p => p.InternalName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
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
        return Dispatch(primary, legacy, name, out error);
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
        return Dispatch(primary, primary, name, out error);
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
