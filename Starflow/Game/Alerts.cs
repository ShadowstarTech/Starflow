using System;
using Dalamud.Game.Gui.Toast;
using Dalamud.Game.Text;
using Dalamud.Interface.ImGuiNotification;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace Starflow;

// Alerts only you see or hear: for the alert cards, Prompt mode, and missed tells.
internal static class Alerts
{
    // Styles are the keys on the Toast card.
    public static void Toast(string text, string style = "normal")
    {
        Ours(text);
        try
        {
            switch (style)
            {
                case "quest": Plugin.Toast.ShowQuest(text, new QuestToastOptions { DisplayCheckmark = true, Position = QuestToastPosition.Centre }); break;
                case "error": Plugin.Toast.ShowError(text); break;
                case "corner":
                    Plugin.Notifications.AddNotification(new Notification { Title = "Starflow", Content = text, Type = NotificationType.Info, InitialDuration = TimeSpan.FromSeconds(8) });
                    break;
                default: Plugin.Toast.ShowNormal(text); break;
            }
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Toast failed"); }
    }

    // The chat sound effects, <se.1> to <se.16>.
    public static void Sound(int effect)
    {
        if (effect is < 1 or > 16) return;
        try { UIGlobals.PlayChatSoundEffect((uint)effect); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Sound failed"); }
    }

    // One of the game's own menu sounds. The numbers are in Core/Sounds.cs.
    public static unsafe void MenuSound(int effect)
    {
        if (!System.Linq.Enumerable.Contains(Sounds.Menu, effect)) return;
        try { UIGlobals.PlaySoundEffect((uint)effect); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Sound failed"); }
    }

    private static string ours = string.Empty;
    private static DateTime oursAt;

    // Something Starflow just showed or printed itself.
    public static bool IsOurs(string text) => ours.Length > 0 && text.EndsWith(ours, StringComparison.Ordinal) && DateTime.UtcNow - oursAt < TimeSpan.FromSeconds(3);

    private static void Ours(string text) => (ours, oursAt) = (text.Trim(), DateTime.UtcNow);

    // A line in your own chat log. Styles are the keys on the Chat Notice card.
    public static void Print(string text, string style, bool tag)
    {
        var line = (tag ? "[Starflow] " : string.Empty) + text;
        Ours(text);
        var type = style switch
        {
            "echo" => XivChatType.Echo,
            "system" => XivChatType.SystemMessage,
            "notice" => XivChatType.Notice,
            "urgent" => XivChatType.Urgent,
            "error" => XivChatType.ErrorMessage,
            _ => (XivChatType?)null,
        };
        if (type is { } kind) Plugin.Chat.Print(new XivChatEntry { Type = kind, Message = line });
        else Plugin.Chat.Print(line);
    }

    public static void Flash()
    {
        try { Dalamud.Utility.Util.FlashWindow(false); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Taskbar flash failed"); }
    }

    public static void Prompt(Configuration cfg, int waiting)
    {
        if (cfg.PromptToast) Toast(waiting == 1 ? "Starflow: a flow is waiting for a yes." : $"Starflow: {waiting} flows are waiting for a yes.");
        if (cfg.PromptSound > 0) Sound(cfg.PromptSound);
    }
}
