using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Ipc.Exceptions;
// Moodles' own status tuple, with its enums as numbers: version, id, icon, title, description, effect, expires, type,
// stacks, stack steps, modifiers, chained id, chain trigger, applier, dispeller, permanent.
using MoodleStatus = (int, System.Guid, int, string, string, string, long, int, int, int, uint, System.Guid, int, string, string, bool);
using MoodlePreset = (System.Guid, System.Collections.Generic.List<System.Guid>, int, string);

namespace Starflow;

// Moodles: which you have, which are on you, and putting them on and off. Only ever on your own character.
internal static partial class Bridges
{
    private const string MoodlesOff = "Moodles is not answering. Is it on?";
    private static IReadOnlyList<MoodleInfo>? myMoodles;
    private static long myMoodlesAt = long.MinValue;
    private static IReadOnlyList<MoodleInfo> allMoodles = [];
    private static long allMoodlesAt = long.MinValue;
    private static IReadOnlyList<MoodleInfo> presets = [];
    private static long presetsAt = long.MinValue;

    // On you now, or null when Moodles is not answering. Asked again only after a change.
    public static IReadOnlyList<MoodleInfo>? MyMoodles()
    {
        HearMoodles();
        // Moodles says when something on you changes. The rest is for one that is switched on or off meanwhile.
        if (!Due(ref myMoodlesAt, myMoodles is null ? 2000 : 15000)) return myMoodles;
        return myMoodles = AskMoodles<List<MoodleStatus>>("GetClientStatusManagerInfoV2") is { } on
            ? on.ConvertAll(s => Known(s.Item2, s.Item4)) : null;
    }

    // Every Moodle you have made, by its place in the list.
    public static IReadOnlyList<MoodleInfo> AllMoodles()
    {
        if (!Due(ref allMoodlesAt, 5000)) return allMoodles;
        return allMoodles = (AskMoodles<List<(Guid, uint, string, string)>>("GetRegisteredMoodlesV2") ?? [])
            .Select(m => new MoodleInfo(m.Item1.ToString(), Moodles.Plain(m.Item4), Moodles.Plain(m.Item3)))
            .OrderBy(m => m.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static IReadOnlyList<MoodleInfo> MoodlePresets()
    {
        if (!Due(ref presetsAt, 5000)) return presets;
        return presets = (AskMoodles<List<MoodlePreset>>("GetPresetsInfoListV2") ?? [])
            .Select(p => new MoodleInfo(p.Item1.ToString(), Moodles.Plain(p.Item4), Moodles.Plain(p.Item4)))
            .OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static MoodleInfo Known(Guid id, string title) =>
        AllMoodles().FirstOrDefault(m => m.Id == id.ToString()) ?? new MoodleInfo(id.ToString(), Moodles.Plain(title), string.Empty);

    // A Moodle card. Value comes with its tokens filled. Slot and original are blank when nothing is put back on stop.
    public static bool RunMoodle(Card card, string value, out string? slot, out string original, out string detail)
    {
        (slot, original) = (null, string.Empty);
        if (MyMoodles() is not { } on) { detail = MoodlesOff; return false; }
        if (card.Option == Moodles.ClearAll)
        {
            detail = $"Took off {on.Count}";
            (slot, original) = (Moodles.Slot(card, string.Empty, string.Empty), Ids(on));
            return TellMoodles("ClearStatusManagerByPtrV2", ref detail);
        }
        // A token can change what the name means, so the id kept with it only counts for a plain name.
        var id = card.Value.Contains('{') ? string.Empty : card.Extra;
        var preset = card.Option == Moodles.Preset;
        if (Moodles.Find(preset ? MoodlePresets() : AllMoodles(), id, value) is not { } moodle)
        {
            detail = value.Length == 0 ? "No name to look for." : $"No {(preset ? "preset" : "Moodle")} named {value}, or more than one. The whole path, such as Folder/Name, tells them apart.";
            return false;
        }
        detail = moodle.Name;
        if (preset)
        {
            (slot, original) = (Moodles.Slot(card, string.Empty, string.Empty), Ids(on));
            return TellMoodles("ApplyPresetByPtrV2", Guid.Parse(moodle.Id), ref detail);
        }

        slot = Moodles.Slot(card, moodle.Id, moodle.Path);
        var scope = Scope(slot ?? string.Empty);
        original = Ids(on.Where(m => scope.Contains(m.Id)));
        // Putting on one that is already on would add a stack to it, or start its timer over.
        return SwapMoodles(scope, card.Option == Moodles.TakeOff ? [] : [moodle.Id], out var error) || Failed(error, out detail);
    }

    public static bool PutBackMoodles(string slot, string original, out string error) =>
        SwapMoodles(Scope(slot), original.Split(',', StringSplitOptions.RemoveEmptyEntries), out error);

    private static string Ids(IEnumerable<MoodleInfo> moodles) => string.Join(',', moodles.Select(m => m.Id));

    // Within a group, only the wanted ones stay on.
    public static bool SwapMoodles(IReadOnlyCollection<string> group, IReadOnlyCollection<string> wanted, out string error)
    {
        error = string.Empty;
        if (MyMoodles() is not { } on) { error = MoodlesOff; return false; }
        var extra = on.Where(m => group.Contains(m.Id) && !wanted.Contains(m.Id)).Select(m => Guid.Parse(m.Id)).ToList();
        if (extra.Count > 0 && !TellMoodles("RemoveMoodlesByPtrV2", extra, ref error)) return false;
        foreach (var id in wanted.Where(w => on.All(m => m.Id != w)))
        {
            if (!Guid.TryParse(id, out var guid) || !TellMoodles("AddOrUpdateMoodleByPtrV2", guid, ref error)) return false;
        }
        return true;
    }

    private static List<string> Scope(string slot)
    {
        const string one = "moodle:", folder = "moodle:in ";
        // Only what a preset could have put on comes off again. One you added yourself stays.
        if (slot == Moodles.All) return (AskMoodles<List<MoodlePreset>>("GetPresetsInfoListV2") ?? []).SelectMany(p => p.Item2).Select(id => id.ToString()).Distinct().ToList();
        if (slot.StartsWith(folder, StringComparison.Ordinal)) return AllMoodles().Where(m => m.Folder == slot[folder.Length..]).Select(m => m.Id).ToList();
        return slot.StartsWith(one, StringComparison.Ordinal) ? [slot[one.Length..]] : [];
    }

    private static bool Failed(string error, out string detail) { detail = error; return false; }

    private static bool Due(ref long at, int every)
    {
        var now = Environment.TickCount64;
        if (at != long.MinValue && now - at < every) return false;
        at = now;
        return true;
    }

    private static T? AskMoodles<T>(string name) where T : class
    {
        try { return Plugin.PluginInterface.GetIpcSubscriber<T>("Moodles." + name).InvokeFunc(); }
        catch (IpcNotReadyError) { return null; }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Moodles {Name} failed", name); return null; }
    }

    private static bool TellMoodles<T>(string name, T what, ref string error) =>
        TellMoodles(ref error, me => Plugin.PluginInterface.GetIpcSubscriber<T, nint, object>("Moodles." + name).InvokeAction(what, me));

    private static bool TellMoodles(string name, ref string error) =>
        TellMoodles(ref error, me => Plugin.PluginInterface.GetIpcSubscriber<nint, object>("Moodles." + name).InvokeAction(me));

    // Error keeps what it had when the call goes through.
    private static bool TellMoodles(ref string error, Action<nint> tell)
    {
        var me = Plugin.ObjectTable.LocalPlayer?.Address ?? 0;
        if (me == 0) { error = "Not logged in."; return false; }
        myMoodlesAt = long.MinValue;
        try { tell(me); return true; }
        catch (IpcNotReadyError) { error = MoodlesOff; }
        catch (Exception ex) { error = "Moodles: " + ex.Message; }
        return false;
    }
}
