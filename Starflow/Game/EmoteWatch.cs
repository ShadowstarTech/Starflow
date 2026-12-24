using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Hooking;
using Lumina.Excel.Sheets;

namespace Starflow;

// Emotes nearby, from the game's own emote handler: who did it, which emote, and whether you were the target.
// The signature and arguments follow EmoteLog (MIT). If a game patch moves the function, Available goes false,
// Emote cards say so, and a Chat card on the emote channel still works.
internal static class EmoteWatch
{
    private const string Signature = "E8 ?? ?? ?? ?? 48 8D 8B ?? ?? ?? ?? 4C 89 74 24";
    private const int MaxLines = 40;
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(2);

    private delegate void OnEmoteDelegate(ulong unk, ulong instigatorAddr, ushort emoteId, ulong targetId, ulong unk2);

    private static Hook<OnEmoteDelegate>? hook;
    private static readonly List<(DateTime At, ushort Id, string Who, bool OnMe, bool ByMe)> lines = [];
    private static readonly object gate = new();
    private static Dictionary<ushort, (string Name, string Command)>? names;
    private static List<string>? pickList;

    public static bool Available => hook is not null;
    public static int Seen { get; private set; }

    public static void Start()
    {
        try
        {
            hook = Plugin.Interop.HookFromSignature<OnEmoteDelegate>(Signature, OnEmote);
            hook.Enable();
        }
        catch (Exception ex)
        {
            hook = null;
            Plugin.Log.Warning(ex, "Emote watch is off: the game's emote function was not found");
        }
    }

    public static void Stop()
    {
        hook?.Dispose();
        hook = null;
        lock (gate) lines.Clear();
    }

    public static List<EmoteLine> Recent()
    {
        var now = DateTime.UtcNow;
        lock (gate)
        {
            if (lines.Count == 0) return [];
            lines.RemoveAll(l => now - l.At > Keep);
            return lines.Select(l =>
            {
                var (name, command) = Name(l.Id);
                return new EmoteLine(name, command, l.Who, l.OnMe, l.ByMe, (now - l.At).TotalSeconds);
            }).ToList();
        }
    }

    // Emote names for the picker, A to Z.
    public static IReadOnlyList<string> Names()
    {
        if (pickList is not null) return pickList;
        Load();
        pickList = names!.Values.Select(n => n.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        return pickList;
    }

    // "Wave" or "/wave" as the command to send, or null when there is no such emote.
    public static string? CommandOf(string text)
    {
        Load();
        var want = text.Trim().TrimStart('/');
        var found = names!.Values.FirstOrDefault(n => n.Command.Length > 0 && (n.Name.Equals(want, StringComparison.OrdinalIgnoreCase) || n.Command.Equals(want, StringComparison.OrdinalIgnoreCase)));
        return found.Command is { Length: > 0 } command ? "/" + command : null;
    }

    private static (string Name, string Command) Name(ushort id)
    {
        Load();
        return names!.TryGetValue(id, out var n) ? n : ($"#{id}", string.Empty);
    }

    private static void Load()
    {
        if (names is not null) return;
        var map = new Dictionary<ushort, (string, string)>();
        try
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<Emote>())
            {
                var name = row.Name.ToString();
                if (name.Length == 0) continue;
                var command = row.TextCommand.ValueNullable?.Command.ToString().TrimStart('/') ?? string.Empty;
                map[(ushort)row.RowId] = (name, command);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Emote sheet read failed");
        }
        names = map;
    }

    private static void OnEmote(ulong unk, ulong instigatorAddr, ushort emoteId, ulong targetId, ulong unk2)
    {
        try
        {
            Seen++;
            var me = Plugin.ObjectTable.LocalPlayer;
            if (me is not null)
            {
                var byMe = (ulong)me.Address == instigatorAddr;
                var onMe = targetId == me.GameObjectId;
                var who = byMe ? me.Name.TextValue : string.Empty;
                if (!byMe)
                {
                    foreach (var obj in Plugin.ObjectTable)
                    {
                        if ((ulong)obj.Address != instigatorAddr) continue;
                        who = obj.Name.TextValue;
                        break;
                    }
                }
                lock (gate)
                {
                    lines.Add((DateTime.UtcNow, emoteId, who, onMe, byMe));
                    if (lines.Count > MaxLines) lines.RemoveAt(0);
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Emote read failed");
        }
        hook!.Original(unk, instigatorAddr, emoteId, targetId, unk2);
    }
}
