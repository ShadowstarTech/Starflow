using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Plugin control card: known actions on plugins that publish them. Each switch reads the current state first,
// so stopping the flow can put it back. Names are from each plugin's own IPC.
internal static partial class Bridges
{
    public const string PandoraFeature = "pandora-feature";
    public const string YesAlreadyPlugin = "yesalready";
    public const string YesAlreadyFeature = "yesalready-feature";
    public const string YesAlreadyPause = "yesalready-pause";
    // One feature, for a while. Each plugin puts its own back.
    public const string YesAlreadyRest = "yesalready-rest";
    public const string PandoraRest = "pandora-rest";

    public const string OpenMain = "open-main";
    public const string OpenConfig = "open-config";

    public static readonly string[] ControlKeys = [YesAlreadyPlugin, YesAlreadyFeature, YesAlreadyPause, YesAlreadyRest, PandoraFeature, PandoraRest, OrchestrionSong, CustomizeProfile, OpenMain, OpenConfig];
    public static readonly string[] ControlNames = ["YesAlready: On or Off", "YesAlready: One Feature", "YesAlready: Pause for a While", "YesAlready: Pause One Feature", "Pandora's Box: One Feature", "Pandora's Box: Pause One Feature", "Orchestrion: Play a Song", "Customize+: One Profile", "Open a Plugin's Window", "Open a Plugin's Settings"];

    public static string ControlPlugin(Card card) => card.Option is OpenMain or OpenConfig ? (card.Value ?? string.Empty).Trim()
        : card.Option == OrchestrionSong ? "orchestrion"
        : card.Option == CustomizeProfile ? "CustomizePlus"
        : card.Option.StartsWith("pandora", StringComparison.Ordinal) ? "PandorasBox" : "YesAlready";

    // Runs the card. Original is "1" or "0" for what was there before, empty when nothing is put back.
    public static bool Control(Card card, out string original, out string detail)
    {
        original = string.Empty;
        var name = (card.Value ?? string.Empty).Trim();
        var plugin = ControlPlugin(card);
        if (!PluginLoaded(plugin))
        {
            detail = $"{plugin} is not loaded.";
            return false;
        }

        switch (card.Option)
        {
            case OpenMain or OpenConfig: return OpenWindow(plugin, card.Option == OpenConfig, out detail);
            case YesAlreadyPlugin:
            {
                if (!TryFunc<bool>("YesAlready.IsPluginEnabled", out var was)) { detail = "YesAlready did not answer."; return false; }
                if (!Act("YesAlready.SetPluginEnabled", card.Flag, out detail)) return false;
                original = was ? "1" : "0";
                detail = $"YesAlready {(card.Flag ? "on" : "off")}";
                return true;
            }
            case YesAlreadyFeature:
            {
                if (!TryFunc<string, bool>("YesAlready.IsBotherEnabled", name, out var was)) { detail = "YesAlready did not answer."; return false; }
                if (!Act("YesAlready.SetBotherEnabled", name, card.Flag, out detail)) return false;
                if (TryFunc<string, bool>("YesAlready.IsBotherEnabled", name, out var now) && now != card.Flag)
                {
                    detail = $"YesAlready kept \"{name}\" {(now ? "on" : "off")}. Check the feature name, or something blocked it.";
                    return false;
                }
                original = was ? "1" : "0";
                detail = $"YesAlready {name} {(card.Flag ? "on" : "off")}";
                return true;
            }
            case YesAlreadyPause:
            {
                var seconds = Math.Clamp(card.Number <= 0 ? 10 : card.Number, 1, 600);
                if (!Act("YesAlready.PausePlugin", seconds * 1000, out detail)) return false;
                detail = "YesAlready paused " + Timing.Say(seconds);
                return true;
            }
            case YesAlreadyRest:
            {
                var seconds = Math.Clamp(card.Number <= 0 ? 10 : card.Number, 1, 600);
                bool paused;
                try { paused = Plugin.PluginInterface.GetIpcSubscriber<string, int, bool>("YesAlready.PauseBother").InvokeFunc(name, seconds * 1000); }
                catch (Exception ex) { detail = "YesAlready refused: " + ex.Message; return false; }
                detail = paused ? $"YesAlready {name} paused {Timing.Say(seconds)}" : $"YesAlready has no feature named \"{name}\", or it is already off.";
                return paused;
            }
            case PandoraRest:
            {
                var seconds = Math.Clamp(card.Number <= 0 ? 10 : card.Number, 1, 600);
                if (!TryFunc<string, bool?>("PandorasBox.GetFeatureEnabled", name, out var on)) { detail = "Pandora's Box did not answer."; return false; }
                if (on is null) { detail = $"Pandora's Box has no feature named \"{name}\"."; return false; }
                if (on is false) { detail = $"Pandora {name} is already off"; return true; }
                if (!Act("PandorasBox.PauseFeature", name, seconds * 1000, out detail)) return false;
                detail = $"Pandora {name} paused {Timing.Say(seconds)}";
                return true;
            }
            case OrchestrionSong:
            {
                if (!PlaySong(card.Number, out detail)) return false;
                // The game's own music comes back when it stops.
                original = "0";
                detail = "Playing " + name;
                return true;
            }
            case CustomizeProfile: return SwitchProfile(name, card.Flag, out original, out detail);
            case PandoraFeature:
            {
                if (!TryFunc<string, bool?>("PandorasBox.GetFeatureEnabled", name, out var was)) { detail = "Pandora's Box did not answer."; return false; }
                if (was is null) { detail = $"Pandora's Box has no feature named \"{name}\"."; return false; }
                if (!Act("PandorasBox.SetFeatureEnabled", name, card.Flag, out detail)) return false;
                if (TryFunc<string, bool?>("PandorasBox.GetFeatureEnabled", name, out var now) && now is bool b && b != card.Flag)
                {
                    detail = $"Pandora's Box kept \"{name}\" {(b ? "on" : "off")}. Something refused or blocked it.";
                    return false;
                }
                original = was.Value ? "1" : "0";
                detail = $"Pandora {name} {(card.Flag ? "on" : "off")}";
                return true;
            }
        }
        detail = "Pick what to control.";
        return false;
    }

    // What Pandora's Box can switch. Asked again after half a minute, and only while a card shows it.
    public static IReadOnlyList<string> PandoraFeatures()
    {
        if (Environment.TickCount64 < pandoraAgain) return pandoraFeatures;
        pandoraAgain = Environment.TickCount64 + 30_000;
        pandoraFeatures = PluginLoaded("PandorasBox") && TryFunc<List<string>>("PandorasBox.GetFeatures", out var all) && all is not null
            ? [.. all.Order(StringComparer.OrdinalIgnoreCase)] : [];
        return pandoraFeatures;
    }

    private static IReadOnlyList<string> pandoraFeatures = [];
    private static long pandoraAgain;

    // Puts back a switch the card changed. Key is ControlSlot's.
    public static bool RestoreControl(string key, string original, out string error)
    {
        error = string.Empty;
        var on = original == "1";
        if (key == SongSlot) return PlaySong(0, out error);
        if (key.StartsWith(ProfileSlot, StringComparison.Ordinal)) return SwitchProfile(key[ProfileSlot.Length..], on, out _, out error);
        if (key == "yesalready") return Act("YesAlready.SetPluginEnabled", on, out error);
        if (key.StartsWith("yesalready:", StringComparison.Ordinal)) return Act("YesAlready.SetBotherEnabled", key["yesalready:".Length..], on, out error);
        if (key.StartsWith("pandora:", StringComparison.Ordinal)) return Act("PandorasBox.SetFeatureEnabled", key["pandora:".Length..], on, out error);
        error = "Nothing to restore for " + key;
        return false;
    }

    private static bool TryFunc<TArg, T>(string name, TArg arg, out T value)
    {
        value = default!;
        try
        {
            value = Plugin.PluginInterface.GetIpcSubscriber<TArg, T>(name).InvokeFunc(arg);
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "IPC {Name} failed", name);
            return false;
        }
    }

    private static bool Act<TArg>(string name, TArg arg, out string error)
    {
        error = string.Empty;
        try
        {
            Plugin.PluginInterface.GetIpcSubscriber<TArg, object>(name).InvokeAction(arg);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{name.Split('.')[0]} refused: {ex.Message}";
            return false;
        }
    }

    private static bool Act<TArg1, TArg2>(string name, TArg1 a, TArg2 b, out string error)
    {
        error = string.Empty;
        try
        {
            Plugin.PluginInterface.GetIpcSubscriber<TArg1, TArg2, object>(name).InvokeAction(a, b);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{name.Split('.')[0]} refused: {ex.Message}";
            return false;
        }
    }
}
