using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Dalamud.Plugin.Ipc.Exceptions;

namespace Starflow;

// Lifestream: travel.
internal static partial class Bridges
{
    // Lifestream travel. Uses its IPC when it is loaded, and falls back to its /li command.
    public static bool Lifestream(string arguments, out string error)
    {
        error = string.Empty;
        var args = (arguments ?? string.Empty).Trim();
        if (args.StartsWith("/li ", StringComparison.OrdinalIgnoreCase)) args = args[4..].Trim();
        if (args.Length == 0)
        {
            error = "No destination.";
            return false;
        }
        if (!PluginLoaded("Lifestream"))
        {
            error = "Lifestream is not loaded.";
            return false;
        }
        try
        {
            if (Plugin.PluginInterface.GetIpcSubscriber<bool>("Lifestream.IsBusy").InvokeFunc())
            {
                error = "Lifestream is busy with another trip.";
                return false;
            }
            Plugin.PluginInterface.GetIpcSubscriber<string, object>("Lifestream.ExecuteCommand").InvokeAction(args);
            return true;
        }
        catch (Exception ex) when (ex is IpcNotReadyError or IpcError)
        {
            Plugin.Log.Verbose(ex, "Lifestream IPC unavailable, using /li");
        }
        if (CommandRegistered("/li") && Plugin.CommandManager.ProcessCommand("/li " + args)) return true;
        error = "Lifestream did not take the command.";
        return false;
    }
}
