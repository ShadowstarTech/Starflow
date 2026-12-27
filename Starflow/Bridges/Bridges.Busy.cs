using System;
using System.Collections.Generic;

namespace Starflow;

// Other plugins that say they are mid-run. Read only: Starflow asks, and holds its own flows while they work.
internal static partial class Bridges
{
    public sealed record BusySource(string Name, string InternalName, string Ipc);

    // Names are each plugin's published IPC. A plugin that is not loaded is skipped without a call.
    public static readonly BusySource[] BusySources =
    [
        new("AutoRetainer", "AutoRetainer", "AutoRetainer.PluginState.IsBusy"),
        new("Artisan", "Artisan", "Artisan.IsBusy"),
        new("vnavmesh", "vnavmesh", "vnavmesh.Path.IsRunning"),
        new("TextAdvance", "TextAdvance", "TextAdvance.IsBusy"),
        new("Dropbox", "Dropbox", "Dropbox.IsBusy"),
        new("Deliveroo", "Deliveroo", "Deliveroo.IsTurnInRunning"),
        new("Lifestream", "Lifestream", "Lifestream.IsBusy"),
        new("XA Slave", "XASlave", "XASlave.IsBusy"),
    ];

    // Asked once per check, and only when a flow or a setting wants to know.
    public static List<string> Busy()
    {
        var list = new List<string>();
        foreach (var source in BusySources)
        {
            if (PluginLoaded(source.InternalName) && TryFunc<bool>(source.Ipc, out var busy) && busy) list.Add(source.Name);
        }
        return list;
    }

    // One IPC read. False when the plugin has not published the name or the call throws.
    internal static bool TryFunc<T>(string name, out T value)
    {
        value = default!;
        try
        {
            value = Plugin.PluginInterface.GetIpcSubscriber<T>(name).InvokeFunc();
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "IPC {Name} failed", name);
            return false;
        }
    }
}
