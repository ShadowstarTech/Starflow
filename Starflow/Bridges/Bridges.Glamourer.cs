using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Dalamud.Plugin.Ipc.Exceptions;

namespace Starflow;

// Glamourer: designs and revert.
internal static partial class Bridges
{
    // Glamourer.Api ApplyFlag: Once | Equipment | Customization, and Equipment | Customization for revert.
    private const ulong DesignFlags = 0x01 | 0x02 | 0x04;
    private const ulong RevertFlags = 0x02 | 0x04;

    private static Dictionary<Guid, string>? Designs()
    {
        foreach (var label in new[] { "Glamourer.GetDesignList.V2", "Glamourer.GetDesignList" })
        {
            try
            {
                return Plugin.PluginInterface.GetIpcSubscriber<Dictionary<Guid, string>>(label).InvokeFunc();
            }
            catch (IpcNotReadyError) { }
            catch (Exception ex) { Plugin.Log.Verbose(ex, "Glamourer {Label} failed", label); }
        }
        return null;
    }

    public static IReadOnlyList<string> GlamourNames()
    {
        var list = Designs();
        if (list is null) return [];
        return list.Values
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool ApplyGlamour(string design, out string error)
    {
        error = string.Empty;
        var name = (design ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            error = "No design.";
            return false;
        }

        var id = Guid.Empty;
        if (!Guid.TryParse(name, out id))
        {
            var list = Designs();
            if (list is null)
            {
                error = "Glamourer is not answering.";
                return false;
            }
            foreach (var pair in list)
            {
                if (!pair.Value.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                id = pair.Key;
                break;
            }
        }
        if (id == Guid.Empty)
        {
            error = $"No Glamourer design named {name}.";
            return false;
        }

        try
        {
            // Glamourer.Api ApplyDesign: (Guid design, int objectIndex, uint key, ulong flags) -> GlamourerApiEc.
            var code = Plugin.PluginInterface
                .GetIpcSubscriber<Guid, int, uint, ulong, int>("Glamourer.ApplyDesign")
                .InvokeFunc(id, 0, 0u, DesignFlags);
            if (code is 0 or 1) return true;
            error = "Glamourer apply returned " + GlamourerCode(code);
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Glamourer apply failed for {Design}", name);
            error = "Glamourer apply failed: " + ex.Message;
            return false;
        }
    }

    public static bool RevertGlamour(out string error)
    {
        error = string.Empty;
        try
        {
            // Glamourer.Api RevertState: (int objectIndex, uint key, ulong flags) -> GlamourerApiEc.
            var code = Plugin.PluginInterface
                .GetIpcSubscriber<int, uint, ulong, int>("Glamourer.RevertState")
                .InvokeFunc(0, 0u, RevertFlags);
            if (code is 0 or 1) return true;
            error = "Glamourer revert returned " + GlamourerCode(code);
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Glamourer revert failed");
            error = "Glamourer revert failed: " + ex.Message;
            return false;
        }
    }

    private static string GlamourerCode(int code) => code switch
    {
        2 => "actor not found",
        3 => "actor not human",
        4 => "design not found",
        6 => "state is locked by another key",
        7 => "invalid state",
        _ => code.ToString(),
    };
}
