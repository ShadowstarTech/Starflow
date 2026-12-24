using System;
using System.Collections.Generic;

namespace Starflow;

// What can be read with no character in: which screen is up, the time, and the plugins.
public sealed partial class World
{
    private static World CaptureLoggedOut()
    {
        var windows = Safe(ReadWindows, GameWindows.None, "The open windows");
        var select = windows.Names.Contains("_CharaSelectListMenu");
        var create = !select && (windows.Names.Contains("_CharaMakeTitle") || windows.Names.Contains("_CharaMakeProgress"));
        var title = !select && !create && (windows.Names.Contains("_TitleMenu") || windows.Names.Contains("_TitleLogo") || windows.Names.Contains("TitleDCWorldMap"));

        var states = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "LoggedOut" };
        if (select) states.Add("CharacterSelect");
        if (create) states.Add("CharacterCreation");
        if (title) states.Add("TitleScreen");
        if (GameWatch.InBackground()) states.Add("Background");
        var busy = Bridges.Busy();
        if (busy.Count > 0) states.Add("PluginBusy");

        var now = DateTime.Now;
        var eorzea = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 144 / 7 / 1000;
        return new World
        {
            Now = now,
            LocalHour = now.Hour,
            LocalMinute = now.Minute,
            EorzeaHour = (int)(eorzea / 3600 % 24),
            EorzeaMinute = (int)(eorzea / 60 % 60),
            States = states,
            BusyPlugins = busy,
            WindowSource = () => windows,
            Saved = Plugin.Instance.Configuration.Saved,
        };
    }
}
