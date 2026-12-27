using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Starflow;

// Which plugin windows are open, from the list ImGui keeps. Read while drawing, four times a second at most, and only when wanted.
internal static class PluginWindows
{
    private const long Every = 250, Old = 2000;
    private static volatile IReadOnlyList<string> open = [];
    private static long readAt = -Old;

    // With the interface hidden nothing is drawn, so nothing counts as open.
    public static bool Known => Environment.TickCount64 - readAt < Old;

    public static IReadOnlyList<string> Open() => Known ? open : [];

    public static unsafe void Read()
    {
        if ((World.Follows & Tracks.Windows) == 0 && !Bridges.Watching) return;
        var now = Environment.TickCount64;
        if (now - readAt < Every) return;
        try
        {
            var names = new List<string>();
            ref var windows = ref ImGui.GetCurrentContext().Windows;
            for (var i = 0; i < windows.Size; i++)
            {
                var window = windows[i];
                if (window.IsNull || !window.WasActive || window.Hidden) continue;
                if ((window.Flags & (ImGuiWindowFlags.ChildWindow | ImGuiWindowFlags.Tooltip | ImGuiWindowFlags.Popup | ImGuiWindowFlags.ChildMenu)) != 0) continue;
                var name = Marshal.PtrToStringUTF8((nint)window.Handle->Name) ?? string.Empty;
                // No title means an overlay or a part of one.
                if (PluginWindowNames.Title(name).Length > 0 && !name.StartsWith("Debug##", StringComparison.Ordinal)) names.Add(name);
            }
            open = names;
            readAt = now;
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Open plugin windows could not be read"); }
    }
}
