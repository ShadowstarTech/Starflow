using System;
using System.Linq;
using Dalamud.Game.Addon.Events;
using Dalamud.Game.Gui.Dtr;

namespace Starflow;

// The entry in the game's server info bar: which flows are on. Click it to open Starflow, or right-click to pause.
internal static class InfoBar
{
    private static IDtrBarEntry? entry;
    // What the entry was last worked out from.
    private static (long Checks, int Revision, bool Paused)? seen;
    private static string shown = string.Empty;

    public static void Tick(Plugin plugin)
    {
        if (!plugin.Configuration.InfoBar)
        {
            Close();
            return;
        }
        var now = (plugin.Engine.Checks, plugin.Configuration.Revision, plugin.IsPaused);
        if (seen == now) return;
        seen = now;
        try
        {
            if (entry is null)
            {
                entry = Plugin.DtrBar.Get("Starflow");
                entry.OnClick = e =>
                {
                    if (e.ClickType == MouseClickType.Right) plugin.TogglePause();
                    else plugin.ToggleMain();
                };
                entry.Shown = true;
            }
            var (text, tip) = Core(plugin);
            if (text + tip == shown) return;
            shown = text + tip;
            entry.Text = text;
            entry.Tooltip = tip;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "The server info bar entry could not be shown");
            plugin.Configuration.InfoBar = false;
        }
    }

    public static void Close()
    {
        if (entry is null) return;
        try { entry.Remove(); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "The server info bar entry could not be removed"); }
        entry = null;
        shown = string.Empty;
        seen = null;
    }

    private static (string Text, string Tip) Core(Plugin plugin)
    {
        const string how = "Click to open Starflow. Right-click to pause.";
        if (plugin.IsPaused) return ("Flows: Paused", "Click to open Starflow. Right-click to resume.");
        if (!plugin.Configuration.Enabled) return ("Flows: Off", "Click to open Starflow, where you can switch it on.");
        var names = plugin.Engine.ActiveNames().ToList();
        return InfoText.For(names, how);
    }
}
