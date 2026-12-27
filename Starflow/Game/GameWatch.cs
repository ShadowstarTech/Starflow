using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Chat;
using Dalamud.Game.DutyState;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;

namespace Starflow;

// Feeds Moments from the game: its own log messages by number, so it works in every language, plus duty and login events.
// Reads only. It asks the server for nothing.
internal static class GameWatch
{
    public static Moments Moments { get; } = new();
    // Game messages of any kind, for the self-check.
    public static int Seen { get; private set; }

    private static readonly Dictionary<ulong, bool> friends = [];
    private static readonly Dictionary<ulong, string> friendNames = [];
    private static readonly Dictionary<ulong, uint> friendHomes = [];
    private static DateTime friendsAt;

    public static void Start()
    {
        Plugin.Chat.LogMessage += OnLogMessage;
        Plugin.ClientState.CfPop += OnPop;
        Plugin.ClientState.LevelChanged += OnLevel;
        Plugin.Duty.DutyStarted += OnStarted;
        Plugin.Duty.DutyWiped += OnWiped;
        Plugin.Duty.DutyCompleted += OnCompleted;
    }

    public static void Stop()
    {
        Plugin.Chat.LogMessage -= OnLogMessage;
        Plugin.ClientState.CfPop -= OnPop;
        Plugin.ClientState.LevelChanged -= OnLevel;
        Plugin.Duty.DutyStarted -= OnStarted;
        Plugin.Duty.DutyWiped -= OnWiped;
        Plugin.Duty.DutyCompleted -= OnCompleted;
        Moments.Clear();
        friends.Clear();
        friendNames.Clear();
        friendHomes.Clear();
    }

    // At the title screen or character list.
    public static void LoggedOut()
    {
        if (Moments.LoggedOut) return;
        Moments.Clear();
        friends.Clear();
        friendNames.Clear();
        friendHomes.Clear();
        Moments.LoggedOut = true;
    }

    // Row numbers in the game's LogMessage sheet.
    private static (string Kind, string What)? Meaning(uint id) => id switch
    {
        3 => (Moments.Invited, "party"),
        4618 => (Moments.Invited, "alliance"),
        1885 => (Moments.Invited, "fc"),
        14 => (Moments.Invited, "ls"),
        9266 => (Moments.Invited, "cwls"),
        5646 => (Moments.Invited, "fellowship"),
        7635 => (Moments.Invited, "pvpteam"),
        7322 => (Moments.Invited, "match"),
        11 or 7488 => (Moments.Invited, "friend"),
        34 => (Moments.Invited, "trade"),
        7402 => (Moments.Invited, "duel"),
        3791 => (Moments.Invited, "ready"),
        3085 => (Moments.Friend, "on"),
        3086 => (Moments.Friend, "off"),
        // Someone is, or was made, the leader. Turned into "leader" only when it is you.
        64 or 65 or 66 => (Moments.Party, "leader"),
        61 or 7446 => (Moments.Party, "joined"),
        4 or 68 or 70 => (Moments.Party, "left"),
        5 or 72 or 73 or 7447 or 7448 => (Moments.Party, "disbanded"),
        60 => (Moments.Party, "someone-joined"),
        67 or 69 or 71 => (Moments.Party, "someone-left"),
        926 => (Moments.Commended, string.Empty),
        _ => null,
    };

    private static void OnLogMessage(ILogMessage message)
    {
        try
        {
            Seen++;
            if (Meaning(message.LogMessageId) is not { } meaning) return;
            var me = Plugin.ObjectTable.LocalPlayer?.Name.TextValue ?? string.Empty;
            var source = message.SourceEntity?.Name.ExtractText() ?? string.Empty;
            var target = message.TargetEntity?.Name.ExtractText() ?? string.Empty;
            bool Mine(string name) => name.Length > 0 && name.Equals(me, StringComparison.OrdinalIgnoreCase);
            var who = source.Length > 0 && !Mine(source) ? source : !Mine(target) ? target : string.Empty;
            var (kind, what) = meaning;
            // "X is now the party leader" is news for a flow only when X is you. 65 is always you.
            if (what == "leader" && message.LogMessageId != 65 && !Mine(source)) return;
            // "You were removed from the party" reads as leaving it.
            if (what == "someone-left" && Mine(source)) what = "left";
            if (what == "someone-joined" && Mine(source)) what = "joined";
            Moments.Add(kind, what, who, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Game message read failed");
        }
    }

    private static void OnLevel(uint job, uint level)
    {
        if (Plugin.DataManager.GetExcelSheet<ClassJob>().GetRowOrDefault(job) is { } row)
            Moments.Add(Moments.Level, row.Abbreviation.ExtractText(), row.Name.ExtractText(), DateTime.UtcNow, (int)level);
    }

    private static void OnPop(ContentFinderCondition duty) => Moments.Add(Moments.Duty, "pop", duty.Name.ExtractText(), DateTime.UtcNow);

    private static void OnStarted(IDutyStateEventArgs args) => DutyMoment("started", args);
    private static void OnWiped(IDutyStateEventArgs args) => DutyMoment("wiped", args);
    private static void OnCompleted(IDutyStateEventArgs args) => DutyMoment("completed", args);

    private static void DutyMoment(string what, IDutyStateEventArgs args) =>
        Moments.Add(Moments.Duty, what, args.ContentFinderCondition.ValueNullable?.Name.ExtractText() ?? string.Empty, DateTime.UtcNow);

    // The game is behind another window.
    public static unsafe bool InBackground()
    {
        var framework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
        return framework != null && framework->WindowInactive;
    }

    // For the pick list, and so Publish knows whose names to leave out.
    public static IReadOnlyCollection<string> FriendNames
    {
        get
        {
            Friends();
            return friendNames.Values;
        }
    }

    // First Last@World, for when it has to be that very person.
    public static IReadOnlyCollection<string> FriendKeys
    {
        get
        {
            Friends();
            var worlds = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.World>();
            return friendNames.Select(f => friendHomes.TryGetValue(f.Key, out var home) && worlds.GetRowOrDefault(home) is { } world ? $"{f.Value}@{world.Name.ExtractText()}" : null)
                .OfType<string>().ToList();
        }
    }

    // A tell just came: whether you're away is only looked at then, and while some are waiting.
    public static void LookAway()
    {
        if (Moments.SetAway(World.IsAway())) Plugin.Instance.CameBack();
    }

    // Friends coming and going, from the friend list the game already has. It refreshes when the game does,
    // such as when you open it. Starflow does not ask for a refresh.
    public static unsafe void Friends()
    {
        var now = DateTime.UtcNow;
        if (now - friendsAt < TimeSpan.FromSeconds(2)) return;
        friendsAt = now;
        try
        {
            var list = InfoProxyFriendList.Instance();
            if (list == null) return;
            foreach (ref readonly var friend in list->CharDataSpan)
            {
                if (friend.ContentId == 0) continue;
                var on = friend.State != 0;
                if (friends.TryGetValue(friend.ContentId, out var was) && was != on)
                    Moments.Add(Moments.Friend, on ? "on" : "off", friend.NameString, now);
                friends[friend.ContentId] = on;
                friendNames[friend.ContentId] = friend.NameString;
                friendHomes[friend.ContentId] = friend.HomeWorld;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Friend list read failed");
        }
    }
}
