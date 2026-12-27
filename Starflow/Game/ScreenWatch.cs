using System;
using Dalamud.Game.Gui.Toast;
using Dalamud.Game.Text.SeStringHandling;

namespace Starflow;

// The messages the game shows on screen. Only listens while a card or Watch wants them.
internal static class ScreenWatch
{
    private static bool listening;

    public static bool Wanted => (World.Follows & Tracks.Screen) != 0 || Bridges.Watching;

    public static void Listen(bool on)
    {
        if (on == listening) return;
        listening = on;
        if (on)
        {
            Plugin.Toast.Toast += OnNormal;
            Plugin.Toast.QuestToast += OnQuest;
            Plugin.Toast.ErrorToast += OnError;
            return;
        }
        Plugin.Toast.Toast -= OnNormal;
        Plugin.Toast.QuestToast -= OnQuest;
        Plugin.Toast.ErrorToast -= OnError;
    }

    private static void OnNormal(ref SeString message, ref ToastOptions options, ref bool isHandled) => Heard("normal", message);
    private static void OnQuest(ref SeString message, ref QuestToastOptions options, ref bool isHandled) => Heard("quest", message);
    private static void OnError(ref SeString message, ref bool isHandled) => Heard("error", message);

    private static void Heard(string kind, SeString message)
    {
        try
        {
            var text = message.TextValue.Trim();
            // Starflow's own would set off the flow that showed it.
            if (text.Length == 0 || Alerts.IsOurs(text)) return;
            GameWatch.Moments.Add(Moments.Screen, kind, text, DateTime.UtcNow);
            if (Bridges.Watching) Bridges.Watched.Add(WatchSource.Screen, string.Empty, kind, [text], DateTime.Now);
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "A message on screen could not be read"); }
    }
}
