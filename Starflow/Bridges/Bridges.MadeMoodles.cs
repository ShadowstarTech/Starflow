using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Ipc;
using MoodleStatus = (int, System.Guid, int, string, string, string, long, int, int, int, uint, System.Guid, int, string, string, bool);

namespace Starflow;

// Moodles made by a flow, and Moodles' own word that something on you changed.
internal static partial class Bridges
{
    // Moodles' marks: you can click it off, and changing it keeps the time it has left.
    private const uint CanClickOff = 1, KeepsTime = 8;
    private const string NotAllowed = "The Moodle didn't go on. In Moodles, open Settings, then tick Allow other plugins apply Moodles and Allow applying moodles from everyone.";
    private static readonly Dictionary<string, MoodleLook> made = [];

    public static ActResult RunMadeMoodle(Card card, World world)
    {
        if (MyMoodles() is null) return new ActResult(false, MoodlesOff);
        var look = MadeMoodles.Filled(card, world, Random.Shared.Next);
        if (look.Title.Length == 0) return new ActResult(false, "It has no title.");
        if (look.Icons.Count == 0) return new ActResult(false, "It has no icon.");
        var slot = MadeMoodles.SlotOf(card);
        var error = string.Empty;
        if (!SendMade(slot, look, ref error)) return new ActResult(false, error);
        made[slot] = look;
        return new ActResult(true, Moodles.Plain(look.Title), slot, "off", Look: () => MadeOn(slot) == false && made.ContainsKey(slot) ? NotAllowed : null, Set: "on");
    }

    // While its flow is on: new words go on the one that is there. One you took off stays off.
    public static void KeepMadeMoodle(Card card, World world)
    {
        var slot = MadeMoodles.SlotOf(card);
        if (!card.Flag || !made.TryGetValue(slot, out var now)) return;
        var look = MadeMoodles.Filled(card, world, _ => 0) with { Icons = now.Icons };
        if (look.Title.Length == 0 || (look.Title == now.Title && look.About == now.About)) return;
        if (MadeOn(slot) != true) return;
        var error = string.Empty;
        if (SendMade(slot, look, ref error)) made[slot] = look;
    }

    // Null when Moodles doesn't answer.
    public static bool? MadeOn(string slot) => MyMoodles() is { } on ? on.Any(m => m.Id == MadeMoodles.IdOf(slot).ToString()) : null;

    public static bool TakeOffMade(string slot, out string error)
    {
        error = string.Empty;
        made.Remove(slot);
        return MadeOn(slot) == false || TellMoodles("RemoveMoodlesByPtrV2", new List<Guid> { MadeMoodles.IdOf(slot) }, ref error);
    }

    private static bool SendMade(string slot, MoodleLook look, ref string error)
    {
        var me = Plugin.Instance.Engine.Last.CharacterKey;
        MoodleStatus status = (2, MadeMoodles.IdOf(slot), look.Icons[0], look.Title, look.About, look.Effect, look.Seconds == 0 ? -1 : look.Seconds * 1000L, look.Type, look.Stacks, 0,
            KeepsTime | (look.ClickOff ? CanClickOff : 0), Guid.Empty, 0, me, string.Empty, false);
        return TellMoodles("AddOrUpdateMoodleByDataByPtrV2", status, ref error);
    }

    // One you made in Moodles, to start a design from.
    public static MoodleLook? DesignOf(string id) =>
        AskMoodles<List<MoodleStatus>>("GetStatusInfoListV2")?.Where(s => s.Item2.ToString() == id).Select(s => new MoodleLook
        {
            Icons = [s.Item3], Title = s.Item4, About = s.Item5, Effect = s.Item6, Seconds = s.Item7 <= 0 ? 0 : (int)Math.Min(s.Item7 / 1000, MadeMoodles.LongestDays * 86400L),
            Type = s.Item8, Stacks = Math.Max(1, s.Item9), ClickOff = (s.Item11 & CanClickOff) != 0,
        }).FirstOrDefault();

    // ---------- changes ----------

    private static ICallGateSubscriber<nint, object>? moodleNews;
    private static readonly MoodleChanges moodleChanges = new();
    private static bool moodlesMoved = true;

    private static void HearMoodles()
    {
        if (moodleNews is not null) return;
        moodleNews = Plugin.PluginInterface.GetIpcSubscriber<nint, object>("Moodles.StatusManagerModified");
        moodleNews.Subscribe(OnMoodles);
    }

    private static void OnMoodles(nint who)
    {
        if (who != (Plugin.ObjectTable.LocalPlayer?.Address ?? 0)) return;
        moodlesMoved = true;
        myMoodlesAt = long.MinValue;
    }

    public static void StopMoodles()
    {
        moodleNews?.Unsubscribe(OnMoodles);
        moodleNews = null;
    }

    // Only looks when Moodles said something changed.
    public static void FollowMoodles(Moments moments, DateTime now)
    {
        HearMoodles();
        if (!moodlesMoved) return;
        if (AskMoodles<List<MoodleStatus>>("GetClientStatusManagerInfoV2") is not { } on) { moodleChanges.Rest(); return; }
        moodlesMoved = false;
        foreach (var (what, title) in moodleChanges.See(on.ConvertAll(s => (s.Item2.ToString(), Moodles.Plain(s.Item4), s.Item9, s.Item7 / 1000d)), now)) moments.Add(Moments.Moodle, what, title, now);
    }

    public static void RestMoodles()
    {
        moodleChanges.Rest();
        moodlesMoved = true;
    }
}
