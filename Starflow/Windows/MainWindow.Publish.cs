using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Publish: a name, a line about it, a look at what goes out, and one button. No account needed.
public sealed partial class MainWindow
{
    private string publishFor = string.Empty;
    private string publishName = string.Empty;
    private string publishAbout = string.Empty;
    private string publishAuthor = string.Empty;
    private long publishAt;
    private FlowItem? publishCopy;
    private List<string> publishStops = [];
    private List<string> publishLook = [];

    private void OpenPublish(FlowItem flow)
    {
        side = Side.Publish;
        selectedCard = null;
        Publisher.Clear();
        if (publishFor == flow.Id) return;
        publishFor = flow.Id;
        publishName = Cut(flow.Name.Trim(), PublishForm.NameMax);
        publishAbout = Cut(flow.Notes.ReplaceLineEndings(" ").Trim(), PublishForm.AboutMax);
        publishAt = 0;
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];

    private void DrawPublish(Configuration cfg, FlowItem flow)
    {
        if (publishFor != flow.Id) OpenPublish(flow);
        ImGui.TextColored(Teal, "Publish This Flow");
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        ImGui.TextWrapped("Share it with other players. Once it's approved, it shows in Templates, Shared flows. No account needed.");
        ImGui.Separator();

        var changed = false;
        ImGui.TextUnformatted("Name");
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputText("##publishname", ref publishName, PublishForm.NameMax);
        ImGui.TextUnformatted("What It Does");
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputTextWithHint("##publishabout", "One line, for example: Sets Busy while you're in a duty.", ref publishAbout, PublishForm.AboutMax);
        ImGui.TextUnformatted("Credit To (Optional)");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##publishauthor", "Any name you like. It is shown with the flow.", ref publishAuthor, PublishForm.AuthorMax);

        // Working out the copy reads the whole flow, so not on every frame.
        var now = Environment.TickCount64;
        if (changed || publishCopy is null || now - publishAt > 500)
        {
            publishAt = now;
            publishCopy = PublishForm.Copy(flow, publishName, publishAbout);
            publishStops = publishCopy is null ? ["This flow can't be read."] : PublishForm.Stops(publishCopy);
            publishLook = publishCopy is null ? [] : PublishForm.Look(publishCopy, cfg.Characters);
        }

        ImGui.Spacing();
        if (Publisher.Sent)
        {
            Ui.Wrapped(Green, Publisher.Message);
            return;
        }
        foreach (var stop in publishStops) Ui.Wrapped(Amber, stop);
        var ready = publishStops.Count == 0 && publishCopy is not null && !Publisher.Sending;
        if (!ready) ImGui.BeginDisabled();
        if (ImGui.Button(Publisher.Sending ? "Sending...##publish" : "Publish##publish") && publishCopy is not null)
            Publisher.Send(PublishForm.Body(publishCopy, publishAuthor, Plugin.AppVersion));
        if (!ready) ImGui.EndDisabled();
        if (Publisher.Message.Length > 0) Ui.Wrapped(Amber, Publisher.Message);

        if (publishCopy is null) return;
        ImGui.Spacing();
        ImGui.Separator();
        if (publishLook.Count > 0)
        {
            Ui.Wrapped(Amber, "Check these first. Everyone will be able to see them.");
            foreach (var look in publishLook) ImGui.TextWrapped("- " + look);
            ImGui.Spacing();
        }
        ImGui.TextUnformatted("What Goes Out");
        foreach (var section in new[] { Section.When, Section.Do, Section.Until, Section.After })
        {
            var cards = publishCopy.In(section);
            if (cards.Count > 0) ImGui.TextWrapped($"{section}: " + string.Join(" · ", cards.Select(c => c.Off ? c.Described + " (off)" : c.Described)));
        }
        if (PublishForm.HasOwnPicks(publishCopy)) ImGui.TextDisabled("Uses your own designs, mods, or collections. Others will need to pick theirs.");
        if (ImGui.SmallButton("Copy All of It")) ImGui.SetClipboardText(Share.One(publishCopy));
        Ui.Tip("Long cards are shown short here. This copies everything that goes out, so you can read it.");
        Ui.Wrapped(Ui.Grey, $"Sent to {Publisher.Host}: the flow, the name, the description, the credit, and Starflow's version. Your folder and flow notes stay here. "
            + "To limit spam, your network address is kept scrambled for about a day.");
    }
}
