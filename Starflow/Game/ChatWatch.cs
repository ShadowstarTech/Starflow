using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling.Payloads;

namespace Starflow;

// Keeps the last couple of minutes of chat so a Chat message card can look back a few seconds.
// Only lines from channels a card can name are kept. Nothing is written to disk.
internal static class ChatWatch
{
    private const int MaxLines = 60;
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(2);
    private static readonly List<(DateTime At, string Channel, string Sender, string Text, bool Mine)> lines = [];
    // Home worlds of the people who wrote, by name. A tell back needs it.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> homeWorlds = new(StringComparer.OrdinalIgnoreCase);
    public static IReadOnlyDictionary<string, string> HomeWorlds => homeWorlds;
    private static readonly object gate = new();

    public static int Seen { get; private set; }

    public static void Start() => Plugin.Chat.ChatMessage += OnMessage;

    public static void Stop()
    {
        Plugin.Chat.ChatMessage -= OnMessage;
        lock (gate) lines.Clear();
    }

    public static List<ChatLine> Recent()
    {
        var now = DateTime.UtcNow;
        lock (gate)
        {
            lines.RemoveAll(l => now - l.At > Keep);
            return lines.Select(l => new ChatLine(l.Channel, l.Sender, l.Text, (now - l.At).TotalSeconds, l.Mine)).ToList();
        }
    }

    public static string? Channel(XivChatType type) => type switch
    {
        XivChatType.Say => "say",
        XivChatType.Yell => "yell",
        XivChatType.Shout => "shout",
        XivChatType.TellIncoming or XivChatType.TellOutgoing => "tell",
        XivChatType.Party or XivChatType.CrossParty => "party",
        XivChatType.Alliance => "alliance",
        XivChatType.FreeCompany => "fc",
        XivChatType.Ls1 or XivChatType.Ls2 or XivChatType.Ls3 or XivChatType.Ls4
            or XivChatType.Ls5 or XivChatType.Ls6 or XivChatType.Ls7 or XivChatType.Ls8 => "ls",
        XivChatType.CrossLinkShell1 or XivChatType.CrossLinkShell2 or XivChatType.CrossLinkShell3 or XivChatType.CrossLinkShell4
            or XivChatType.CrossLinkShell5 or XivChatType.CrossLinkShell6 or XivChatType.CrossLinkShell7 or XivChatType.CrossLinkShell8 => "cwls",
        XivChatType.NoviceNetwork => "novice",
        XivChatType.CustomEmote or XivChatType.StandardEmote => "emote",
        XivChatType.PvPTeam => "pvpteam",
        XivChatType.Echo => "echo",
        // Where Dalamud puts what plugins print, unless the player picked another channel for it.
        XivChatType.Debug or XivChatType.Notice or XivChatType.Urgent => WatchLog.ChatPlugin,
        _ => type == Plugin.PluginInterface.GeneralChatType ? WatchLog.ChatPlugin : null,
    };

    // The last combat log line that hurt you, and whether a player (or a player's pet) caused it.
    public static DateTime HurtAt { get; private set; } = DateTime.MinValue;
    public static bool HurtByPlayer { get; private set; }

    private static void OnMessage(IHandleableChatMessage msg)
    {
        try
        {
            var type = msg.LogKind;
            Seen++;
            if (type == XivChatType.Damage && msg.TargetKind == XivChatRelationKind.LocalPlayer)
            {
                HurtAt = DateTime.UtcNow;
                HurtByPlayer = msg.SourceKind is XivChatRelationKind.PartyMember or XivChatRelationKind.AllianceMember or XivChatRelationKind.OtherPlayer
                    or XivChatRelationKind.PetOrCompanionParty or XivChatRelationKind.PetOrCompanionAlliance or XivChatRelationKind.PetOrCompanionOther;
                return;
            }
            var sender = msg.Sender;
            var message = msg.Message;
            var channel = Channel(type);
            if (channel is null) return;
            var player = sender.Payloads.OfType<PlayerPayload>().FirstOrDefault();
            var name = player?.PlayerName ?? sender.TextValue;
            if (player?.World.ValueNullable?.Name.ToString() is { Length: > 0 } homeWorld)
            {
                if (homeWorlds.Count > 500) homeWorlds.Clear();
                homeWorlds[name] = homeWorld;
            }
            var me = Plugin.ObjectTable.LocalPlayer?.Name.TextValue ?? string.Empty;
            var mine = type == XivChatType.TellOutgoing
                || (me.Length > 0 && (name.Equals(me, StringComparison.OrdinalIgnoreCase) || sender.TextValue.EndsWith(me, StringComparison.OrdinalIgnoreCase)));
            if (type == XivChatType.Echo || channel == WatchLog.ChatPlugin) name = string.Empty;
            var text = message.TextValue;
            if (channel == WatchLog.ChatPlugin)
            {
                if (text.StartsWith("[Starflow]", StringComparison.Ordinal) || Alerts.IsOurs(text)) return;
                if (Bridges.Watching) Bridges.Watched.Add(WatchSource.Chat, string.Empty, "chat", [text], DateTime.Now);
            }
            // Answering a tell means you saw them.
            if (type == XivChatType.TellOutgoing) GameWatch.Moments.SeenMissed();
            else if (type == XivChatType.TellIncoming && !mine)
            {
                GameWatch.LookAway();
                GameWatch.Moments.TellFrom(name, text, DateTime.UtcNow);
            }
            lock (gate)
            {
                lines.Add((DateTime.UtcNow, channel, name, text, mine));
                if (lines.Count > MaxLines) lines.RemoveAt(0);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Chat read failed");
        }
    }
}
