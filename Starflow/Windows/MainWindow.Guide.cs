using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Build It With Me: when, do, and after, in plain words. Also the examples on a card, from the same list.
public sealed partial class MainWindow
{
    private Phrase? guideWhen;
    private readonly List<Phrase> guideDo = [];
    private bool guideBack = true;
    private string guideSearch = string.Empty;
    private string guideName = string.Empty;

    private void OpenGuide()
    {
        side = Side.Guide;
        selectedCard = null;
        guideWhen = null;
        guideDo.Clear();
        (guideBack, guideSearch, guideName) = (true, string.Empty, string.Empty);
    }

    private void DrawGuide(Configuration cfg)
    {
        ImGui.TextColored(Teal, "Build It With Me");
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        ImGui.Separator();

        // What you have picked so far reads as one sentence, and each part can be taken back.
        if (guideWhen is { } when)
        {
            if (ImGui.SmallButton("Change##when")) { guideWhen = null; guideSearch = string.Empty; }
            ImGui.SameLine();
            Ui.Wrapped(Ui.Green, "When " + when.Say);
        }
        foreach (var phrase in guideDo.ToList())
        {
            if (ImGui.SmallButton("Remove##" + phrase.Say)) guideDo.Remove(phrase);
            ImGui.SameLine();
            Ui.Wrapped(Ui.Green, Capital(phrase.Say));
        }

        if (guideWhen is null)
        {
            ImGui.TextUnformatted("1 of 3: When should it happen?");
            if (PickPhrase(true) is { } picked) (guideWhen, guideSearch) = (picked, string.Empty);
            return;
        }

        ImGui.Spacing();
        ImGui.TextUnformatted(guideDo.Count == 0 ? "2 of 3: What should Starflow do?" : "Anything else?");
        if (guideDo.Count > 0)
        {
            ImGui.TextUnformatted("3 of 3: And afterwards?");
            if (ImGui.RadioButton("Put Things Back", guideBack)) guideBack = true;
            Ui.Tip("Settings, looks, and plugins go back to how they were once it is no longer true.");
            ImGui.SameLine();
            if (ImGui.RadioButton("Leave Them", !guideBack)) guideBack = false;
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##guideName", Phrases.NameFor(guideWhen, guideDo), ref guideName, 80);
            if (ImGui.Button("Create Flow"))
            {
                var flow = Phrases.Build(guideWhen, guideDo, guideBack, guideName);
                Add(cfg, flow);
                side = Side.Card;
                // The first card with something left to pick or write is the one to look at.
                selectedCard = (flow.Cards.Find(c => Catalog.Missing(c) is not null) ?? flow.Cards.Find(c => c.Section == Section.Do))?.Id;
                return;
            }
            Ui.Tip("It comes in switched off. Look it over, press Try It, then tick On.");
            ImGui.Separator();
        }
        if (PickPhrase(false) is { } todo) { guideDo.Add(todo); guideSearch = string.Empty; }
    }

    private Phrase? PickPhrase(bool when)
    {
        Phrase? picked = null;
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##guideSearch", when ? "Say it: I log in, it rains, someone waves..." : "Say it: turn the music down, play a sound...", ref guideSearch, 60);
        var searching = guideSearch.Trim().Length > 0;
        var hits = searching ? Phrases.Search(when, guideSearch) : [.. Phrases.For(when)];
        if (hits.Count == 0) Ui.Wrapped(Ui.Grey, "Nothing here says that yet. Try other words, or make the flow by hand with + Add, which has every card.");
        foreach (var topic in hits.Select(p => p.Topic).Distinct().ToList())
        {
            ImGui.TextColored(Ui.Grey, topic.ToUpperInvariant());
            foreach (var phrase in hits.Where(p => p.Topic == topic))
            {
                if (guideDo.Contains(phrase)) continue;
                if (ImGui.Selectable($"{(when ? "When " + phrase.Say : Capital(phrase.Say))}##guide{phrase.Say}")) picked = phrase;
            }
        }
        return picked;
    }

    // One click sets the card up like the example.
    private static void DrawExamples(Configuration cfg, Card card)
    {
        var examples = Phrases.For(card);
        if (examples.Count == 0) return;
        if (ImGui.SmallButton("Examples")) ImGui.OpenPopup("examples");
        Ui.Tip("Sets this card up like one of these. Undo brings back what you had.");
        if (!ImGui.BeginPopup("examples")) return;
        foreach (var example in examples)
        {
            if (!ImGui.Selectable(example.When ? "When " + example.Say : Capital(example.Say))) continue;
            example.Fill(card);
            cfg.Save();
        }
        ImGui.EndPopup();
    }
}
