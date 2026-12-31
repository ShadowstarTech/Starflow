using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for saved values and Moodles.
public sealed partial class MainWindow
{
    private bool EditSavedCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.SaveValue: EditSaveValue(cfg, card, here); return true;
            case CardType.Saved:
                ValueName(cfg, card, here);
                MatchText(cfg, "Is", v => card.Value = v, card.Value, "blank for any value, >=4, =exact, a word, /regex/");
                if (here.SavedText(card.Option) is { Length: > 0 and <= 80 } now && Ui.Current(now, id: "saved")) { card.Value = "=" + now; cfg.Save(); }
                ImGui.TextDisabled("Leave Is blank and tick Not to match when nothing is saved. Tokens work too, such as ={job}.");
                return true;
            case CardType.Moodle: EditMoodle(cfg, card, here); return true;
            case CardType.MoodleOn:
                MatchText(cfg, "Moodle", v => { card.Value = v; card.Extra = string.Empty; }, card.Value, "blank for any, a name, /regex/");
                PickMoodle(cfg, "on", Bridges.AllMoodles, m => { card.Value = m.Name; card.Extra = m.Id; });
                Pick(cfg, "On You Now", (here.Moodles ?? []).Select(m => m.Name).ToList(), v => { card.Value = v; card.Extra = string.Empty; });
                MoodlesNote();
                return true;
            case CardType.MoodleKeep: EditMoodleKeep(cfg, card, here); return true;
        }
        return false;
    }

    private static void ValueName(Configuration cfg, Card card, World here)
    {
        Text(cfg, "Name", v => card.Option = v, card.Option, "battery");
        Pick(cfg, "Saved", cfg.Saved.Select(v => v.Name).Distinct().OrderBy(n => n).ToList(), v => card.Option = v);
        if (SavedValues.Clean(card.Option).Length == 0) return;
        ImGui.TextDisabled($"Use it anywhere as {SavedValues.Token(card.Option)}. Now: {(here.SavedText(card.Option) is { Length: > 0 } now ? Short(now) : "nothing saved")}");
    }

    private void EditSaveValue(Configuration cfg, Card card, World here)
    {
        ValueName(cfg, card, here);
        var how = SavedValues.How(card);
        var index = (int)how;
        if (Ui.Combo("How", ref index, SavedValues.HowNames, SavedValues.HowNames.Length))
        {
            (card.Number, card.Value, card.Extra) = (index, string.Empty, string.Empty);
            how = SavedValues.How(card);
            cfg.Save();
        }
        switch (how)
        {
            case SaveHow.Text:
                Text(cfg, "Value", v => card.Value = v, card.Value, "{zone}, {pfcomment}, or your own words");
                TokenHint(card.Value, here);
                break;
            case SaveHow.Add:
                Text(cfg, "Add", v => card.Value = v, card.Value, "1, or -1 to count down");
                ImGui.TextDisabled("Counts from 0 the first time.");
                break;
            case SaveHow.Ask:
                PickShared(cfg, "save", e => e.Kind == IpcKind.Function, e => { card.Value = e.Name; card.Extra = Defaults(e); card.Part = null; });
                if (card.Value.Length > 0) ImGui.TextWrapped(card.Value);
                if (Bridges.Shared.Find(card.Value) is { } entry)
                {
                    ArgFields(cfg, card, entry);
                    if (!entry.Reads) Trust(cfg, entry);
                    EditPart(cfg, card);
                }
                break;
            case SaveHow.Setting:
                Text(cfg, "Plugin", v => card.Value = v, card.Value, "internal name");
                PickPlugin(cfg, "save", v => { card.Value = v; card.Extra = string.Empty; });
                Text(cfg, "Setting", v => card.Extra = v, card.Extra, "General/Enabled");
                PickSetting(cfg, card);
                break;
        }
        var shared = card.Flag;
        if (ImGui.Checkbox("Same for Every Character", ref shared)) { card.Flag = shared; cfg.Save(); }
        Ui.Tip("Off keeps one for each character.");
        if (SavedValues.CanFollow(how))
        {
            var follow = card.Permanent;
            if (ImGui.Checkbox("Keep It Up to Date While This Flow Is On", ref follow)) { card.Permanent = follow; cfg.Save(); }
            ImGui.TextDisabled(follow
                ? "Follows every change. A blank is skipped, so the last real value is still there after a logout or a loading screen."
                : "Saved once, when this card runs.");
        }
        if (ImGui.SmallButton("Open Saved Values")) plugin.OpenValues();
    }

    private void EditMoodle(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Do", Moodles.Keys, Moodles.Names, v => { card.Option = v; card.Value = card.Extra = string.Empty; RandomPick.Off(card); }, card.Option);
        if (card.Option == Moodles.ClearAll)
        {
            ImGui.TextDisabled("Takes off all your Moodles. One with a timer starts over when it goes back on.");
            MoodlesNote();
            return;
        }
        var preset = card.Option == Moodles.Preset;
        if (Many(card))
        {
            EditList(cfg, card, new ListSpec(preset ? "Presets" : "Moodles", MoodleRows(preset ? Bridges.MoodlePresets() : Bridges.AllMoodles()), "Search your Moodles"));
        }
        else
        {
            Text(cfg, preset ? "Preset" : "Moodle", v => { card.Value = v; card.Extra = string.Empty; }, card.Value, preset ? "preset name" : "Battery/80%, or {v:battery}");
            PickMoodle(cfg, "do", preset ? Bridges.MoodlePresets : Bridges.AllMoodles, m => { card.Value = m.Name; card.Extra = m.Id; });
        }
        if (RandomPick.Can(card)) RandomTick(cfg, card);
        if (card.Option == Moodles.PutOn)
            Flag(cfg, card, "Take Off the Others in Its Folder", "Only one from that folder stays on. Good for levels, such as a battery.", "Leaves your other Moodles alone.");
        if (Said(card).Contains('{')) TokenHint(Said(card), here);
        ImGui.TextDisabled(preset ? "Going back, Moodles from your presets come off, and what you had before goes on again." : "What was there before is put back on stop. One with a timer starts over.");
        MoodlesNote();
    }

    private static List<ListItem> MoodleRows(IEnumerable<MoodleInfo> moodles) =>
        moodles.DistinctBy(m => m.Name).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).Select(m => new ListItem(m.Name, m.Name[(m.Name.LastIndexOf('/') + 1)..], m.Folder, string.Empty, m.Title)).ToList();

    private void EditMoodleKeep(Configuration cfg, Card card, World here)
    {
        ImGui.TextWrapped("While this flow is on, Starflow remembers which of these you have on. It puts them back after a login, zone change, or world visit.");
        var group = Moodles.Group(card.Extra);
        void Save(IEnumerable<(string, string)> now) { card.Extra = Moodles.Pack(now); cfg.Save(); }
        PickMoodle(cfg, "keep", () => Bridges.AllMoodles().Where(m => group.All(g => g.Id != m.Id)).ToList(), m => Save(group.Append((m.Id, m.Name))));
        ImGui.SameLine();
        var all = Bridges.AllMoodles();
        Pick(cfg, "Whole Folder", all.Select(m => m.Folder).Where(f => f.Length > 0).Distinct().ToList(), folder =>
            Save(group.Concat(all.Where(m => m.Folder == folder).Select(m => (m.Id, m.Name)))));
        for (var i = 0; i < group.Count; i++)
        {
            if (ImGui.SmallButton($"x##moodle{i}")) { Save(group.Where((_, at) => at != i)); break; }
            ImGui.SameLine();
            Ui.Dot(here.Moodles?.Any(m => m.Id == group[i].Id) == true, Green);
            ImGui.SameLine();
            ImGui.TextUnformatted(group[i].Name);
        }
        Text(cfg, "Saved As", v => card.Value = v, card.Value, "battery");
        if (SavedValues.Find(cfg.Saved, card.Value, here.CharacterKey) is { } saved)
            ImGui.TextWrapped($"Remembered for this character: {(saved.Value.Length > 0 ? saved.Value : "none on")}, since {saved.At.ToLocalTime():MMM d, HH:mm}.");
        ImGui.TextDisabled($"The names are also in {SavedValues.Token(card.Value)}. Timers start over.");
        MoodlesNote();
    }

    private void PickMoodle(Configuration cfg, string id, Func<IReadOnlyList<MoodleInfo>> list, Action<MoodleInfo> set) =>
        Picker("Your Moodles...", "moodle" + id, 380, search =>
        {
            var rows = list();
            if (rows.Count == 0) ImGui.TextDisabled("Nothing to pick. Is Moodles on?");
            foreach (var moodle in rows)
            {
                if (!Hit(search, moodle.Name, moodle.Title)) continue;
                if (!ImGui.Selectable($"{moodle.Name}##{moodle.Id}")) continue;
                set(moodle);
                cfg.Save();
                return true;
            }
            return false;
        });

    private static void MoodlesNote()
    {
        if (Bridges.MyMoodles() is null) Ui.Wrapped(Amber, "The Moodles plugin is not on, so this card waits.");
    }
}
