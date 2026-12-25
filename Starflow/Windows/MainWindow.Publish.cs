using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Publish: a name, a line about it, a look at what goes out, and one button. No account needed.
public sealed partial class MainWindow
{
    private string publishFor = string.Empty;
    // Set while a whole folder is being published.
    private string publishFolder = string.Empty;
    private string publishName = string.Empty;
    private string publishAbout = string.Empty;
    private string publishCredit = string.Empty;
    private readonly HashSet<string> publishKeep = [];
    private long publishAt;
    private PublishForm.Draft? publishDraft;
    private List<string> publishStops = [];

    private void OpenPublish(FlowItem flow) => OpenPublish(flow.Id, flow.Name, string.Empty);

    private void OpenPublishFolder(string folder) => OpenPublish(FlowSwitch.ForFolder(folder), Folders.Leaf(folder), folder);

    private void OpenPublish(string key, string name, string folder)
    {
        side = Side.Publish;
        selectedCard = null;
        publishFolder = folder;
        Publisher.Clear();
        if (publishFor == key) return;
        publishFor = key;
        publishName = Cut(name.Trim(), PublishForm.NameMax);
        // Your notes can hold anything, so they are not copied in.
        publishAbout = string.Empty;
        publishKeep.Clear();
        publishDraft = null;
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];

    // Every player name Starflow has at hand, so none of them slips out in something typed.
    private List<string> PeopleSeen(Configuration cfg)
    {
        var here = plugin.Engine.Last;
        return [.. cfg.Characters, here.CharacterName, here.TargetName, .. here.NearbyNames, .. here.Party.Select(u => u.Name), .. GameWatch.FriendNames,
            .. ChatWatch.Recent().Select(l => l.Sender), .. EmoteWatch.Recent().Select(e => e.Who)];
    }

    // No flow: the folder is what goes out.
    private void DrawPublish(Configuration cfg, FlowItem? flow)
    {
        if (flow is not null && publishFor != flow.Id) OpenPublish(flow);
        ImGui.TextColored(Teal, flow is null ? "Publish Folder " + publishFolder : "Publish This Flow");
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        ImGui.TextWrapped("Share it with everyone. Once approved, it shows under Templates, Shared Flows from GitHub.");
        ImGui.Separator();

        var changed = false;
        ImGui.TextUnformatted("Name");
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputTextWithHint("##publishname", "Example: Mute Far Bards", ref publishName, PublishForm.NameMax);
        ImGui.TextUnformatted("What It Does");
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputTextWithHint("##publishabout", "The idea behind it, in a line or two.", ref publishAbout, PublishForm.AboutMax);
        ImGui.TextUnformatted("Credit (Optional)");
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputTextWithHint("##publishcredit", "A nickname, not a character's name.", ref publishCredit, PublishForm.CreditMax);

        // Working out the copy reads the whole flow, so not on every frame.
        var now = Environment.TickCount64;
        if (changed || publishDraft is null || now - publishAt > 500) RefreshPublish(cfg, flow, now);
        if (publishDraft is not { } draft) { Ui.Wrapped(Amber, flow is null ? "This folder has no flows in it." : "This flow can't be read."); return; }

        if (draft.Typed.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted("Typed Text");
            ImGui.TextDisabled("Left out unless you tick it. Everyone will be able to read it.");
            foreach (var typed in draft.Typed)
            {
                var keep = publishKeep.Contains(typed.CardId);
                var blocked = typed.Why.Length > 0;
                if (blocked) { keep = false; ImGui.BeginDisabled(); }
                if (ImGui.Checkbox($"{typed.Kind}: {Short(typed.Text.Replace('\n', ' '))}##keep{typed.CardId}", ref keep))
                {
                    if (keep) publishKeep.Add(typed.CardId); else publishKeep.Remove(typed.CardId);
                    publishAt = 0;
                }
                if (blocked) ImGui.EndDisabled();
                if (blocked) Ui.Wrapped(Amber, typed.Why);
            }
        }

        ImGui.Spacing();
        if (Publisher.Sent)
        {
            Ui.Wrapped(Green, Publisher.Message);
            return;
        }
        foreach (var stop in publishStops) Ui.Wrapped(Amber, stop);
        if (!Publisher.IsOpen) Ui.Wrapped(Amber, "Publishing isn't open yet.");
        var ready = publishStops.Count == 0 && Publisher.IsOpen && !Publisher.Sending;
        if (!ready) ImGui.BeginDisabled();
        if (ImGui.Button(Publisher.Sending ? "Sending...##publish" : "Publish##publish"))
        {
            // Once more with what is on screen now, so nothing older goes out.
            RefreshPublish(cfg, flow, now);
            if (publishStops.Count == 0 && publishDraft is { } final) Publisher.Send(final, publishCredit);
        }
        if (!ready) ImGui.EndDisabled();
        if (Publisher.Message.Length > 0) Ui.Wrapped(Amber, Publisher.Message);

        ImGui.Separator();
        ImGui.TextUnformatted(draft.Flows.Count == 1 ? "What Goes Out" : $"What Goes Out: {draft.Flows.Count} Flows");
        foreach (var each in draft.Flows)
        {
            if (flow is null) ImGui.TextColored(Teal, each.Name);
            foreach (var section in new[] { Section.When, Section.Do, Section.Until, Section.After })
            {
                var cards = each.In(section);
                if (cards.Count > 0) ImGui.TextWrapped($"{section}: " + string.Join(" · ", cards.Select(c => c.Off ? c.Title + " (off)" : c.Title)));
            }
        }
        if (ImGui.SmallButton("Copy All of It")) ImGui.SetClipboardText(flow is null ? Share.All(draft.Flows) : Share.One(draft.Flow));
        Ui.Tip("Everything that goes out, so you can read it.");
        if (draft.LeftOut.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted("Left Out");
            ImGui.TextDisabled("These are personal, so others get the card switched off and pick their own.");
            foreach (var left in draft.LeftOut) ImGui.TextWrapped("- " + Short(left.Replace('\n', ' ')));
        }
        ImGui.Spacing();
        Ui.Wrapped(Ui.Grey, "Sent to Starflow's maker through a Google Form. " + (flow is null ? "Notes and card descriptions are left out." : "Folders, notes, and card descriptions are left out."));
    }

    private void RefreshPublish(Configuration cfg, FlowItem? flow, long now)
    {
        publishAt = now;
        var people = PeopleSeen(cfg);
        publishDraft = flow is null ? PublishForm.MakeFolder(cfg.Flows, publishFolder, publishName, publishAbout, people, publishKeep)
            : PublishForm.Make(flow, publishName, publishAbout, people, publishKeep);
        publishStops = publishDraft is null ? ["This flow can't be read."] : PublishForm.Stops(publishDraft, publishCredit, people);
    }
}
