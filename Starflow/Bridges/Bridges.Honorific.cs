using System;
using Dalamud.Plugin.Ipc.Exceptions;

namespace Starflow;

// Honorific: a title on your own character. Your titles in Honorific stay as they are, and come back once this is cleared.
internal static partial class Bridges
{
    private const uint HonorificVersion = 3;
    private const string HonorificOff = "Honorific is not answering. Is it on?";

    public static bool SetHonorific(TitleLook look, out string error)
    {
        if (!TellHonorific(() => Plugin.PluginInterface.GetIpcSubscriber<int, string, object>("Honorific.SetCharacterTitle").InvokeAction(0, Titles.ToHonorific(look)), out error)) return false;
        return true;
    }

    // Nothing to clear once Honorific is off.
    public static bool ClearHonorific(out string error)
    {
        error = string.Empty;
        return !PluginLoaded("Honorific") || TellHonorific(() => Plugin.PluginInterface.GetIpcSubscriber<int, object>("Honorific.ClearCharacterTitle").InvokeAction(0), out error);
    }

    // The title Honorific shows on you, or null when it does not answer.
    public static string? HonorificTitle()
    {
        try { return Titles.FromHonorific(Plugin.PluginInterface.GetIpcSubscriber<string>("Honorific.GetLocalCharacterTitle").InvokeFunc()); }
        catch (IpcNotReadyError) { return null; }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Honorific did not say the title"); return null; }
    }

    private static bool TellHonorific(Action tell, out string error)
    {
        error = string.Empty;
        try
        {
            var (version, _) = Plugin.PluginInterface.GetIpcSubscriber<(uint, uint)>("Honorific.ApiVersion").InvokeFunc();
            if (version != HonorificVersion)
            {
                error = "This Honorific sets titles in a way Starflow does not know yet.";
                return false;
            }
            tell();
            return true;
        }
        catch (IpcNotReadyError) { error = HonorificOff; }
        catch (Exception ex) { error = "Honorific: " + ex.Message; }
        return false;
    }
}
