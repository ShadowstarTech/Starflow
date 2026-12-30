using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The + Add list: a search box, recently used cards, every card under its group heading, then the last events, live.
public sealed partial class MainWindow
{
    private const int RecentMax = 6;
    private const int FeedRows = 5;
    private string addSearch = string.Empty;
    private List<FeedLine> feed = [];
    private bool feedHeld;

    private void DrawAddList(Configuration cfg, FlowItem flow, Section section, bool condition)
    {
        ImGui.TextDisabled(condition ? "Conditions. The same list serves When and Until." : "Actions. The same list serves Do and After.");
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(460);
        var enter = ImGui.InputTextWithHint("##addSearch", condition ? "Say it: when I log in, someone waves, rain..." : "Say it: turn the music down, play a sound...", ref addSearch, 40, ImGuiInputTextFlags.EnterReturnsTrue);

        var hits = Catalog.Search(section, addSearch);
        // A search also finds single states, such as GPose, and adds the State card already set to it.
        var states = condition && addSearch.Trim().Length > 0 ? StateTable.Search(addSearch) : [];
        if (enter && hits.Count == 0 && states.Count == 0 && Phrases.Search(condition, addSearch) is [var closest, ..])
        {
            AddCard(cfg, flow, section, closest.Type, closest.Make(section));
            ImGui.CloseCurrentPopup();
            return;
        }
        if (enter && hits.Count == 0 && states.Count > 0)
        {
            AddState(cfg, flow, section, states[0]);
            return;
        }
        if (enter && hits.Count > 0)
        {
            AddCard(cfg, flow, section, hits[0].Type);
            ImGui.CloseCurrentPopup();
            return;
        }

        var said = Phrases.Search(condition, addSearch);
        var popular = condition && addSearch.Trim().Length > 0 ? PopularPicks.Find(addSearch, IsShared) : [];
        var rowHeight = ImGui.GetTextLineHeightWithSpacing();
        var live = condition && addSearch.Trim().Length == 0;
        if (!condition && (addSearch.Trim().Length == 0 || "game macro paste".Contains(addSearch.Trim(), System.StringComparison.OrdinalIgnoreCase)))
        {
            if (ImGui.SmallButton("Paste a Game Macro"))
            {
                var steps = MacroText.Read(ImGui.GetClipboardText(), section, out var left);
                flow.Cards.AddRange(steps);
                if (steps.Count > 0) cfg.Save();
                Plugin.Notify(steps.Count == 0 ? "No macro on your clipboard. Copy its lines in the game, then try again."
                    : $"Added {steps.Count} cards from your macro.{(left > 0 ? $" {left} {(left == 1 ? "line" : "lines")} left out, such as an icon or text without a command." : string.Empty)}");
                ImGui.CloseCurrentPopup();
            }
            Ui.Tip("Copy the lines of a macro in the game first. Each line becomes a Command card, and its waits become Wait cards.");
        }
        ImGui.BeginChild("addList", new Vector2(460, System.Math.Min(live ? 360 : 420, (hits.Count + states.Count + popular.Count + said.Count + 8) * rowHeight)), false);
        if (addSearch.Trim().Length > 0)
        {
            if (hits.Count + states.Count + popular.Count + said.Count == 0) ImGui.TextDisabled("Nothing matches. Try a shorter word, or say it another way.");
            foreach (var phrase in said)
            {
                if (ImGui.Selectable($"{(condition ? "When " : string.Empty)}{(condition ? phrase.Say : Capital(phrase.Say))}##say{phrase.Say}"))
                {
                    AddCard(cfg, flow, section, phrase.Type, phrase.Make(section));
                    ImGui.CloseCurrentPopup();
                }
                Tip($"Adds {CardTable.Find(phrase.Type)?.Label}, ready to go. You can change it after.");
                ImGui.SameLine(340);
                ImGui.TextDisabled(CardTable.Find(phrase.Type)?.Label ?? string.Empty);
            }
            if (said.Count > 0 && hits.Count > 0) ImGui.Separator();
            foreach (var desc in hits) AddRow(cfg, flow, section, desc, true);
            foreach (var state in states)
            {
                if (ImGui.Selectable($"{state.Label}##state{state.Key}")) AddState(cfg, flow, section, state);
                Tip(state.Hint);
                ImGui.SameLine(260);
                ImGui.TextDisabled("State, ready to go");
            }
            foreach (var pick in popular)
            {
                if (ImGui.Selectable($"{pick.Label}##{pick.Function}"))
                {
                    PopularPicks.Use(AddCard(cfg, flow, section, CardType.PluginRead), pick);
                    cfg.Save();
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine(260);
                ImGui.TextDisabled("Plugin Status, ready to go");
            }
            if (hits.Count + states.Count > 0) ImGui.TextDisabled("Enter adds the first one.");
        }
        else
        {
            var recent = cfg.RecentCards
                .Select(type => hits.FirstOrDefault(d => d.Type == type))
                .Where(d => d is not null)
                .Take(RecentMax)
                .ToList();
            if (recent.Count > 0)
            {
                Heading("Recently Used");
                foreach (var desc in recent) AddRow(cfg, flow, section, desc!, false, "recent");
            }
            foreach (var group in Catalog.Headings(section))
            {
                var inGroup = hits.Where(d => d.Group == group && (!cfg.Simple || Phrases.Common.Contains(d.Type))).ToList();
                if (inGroup.Count == 0) continue;
                Heading(group);
                foreach (var desc in inGroup) AddRow(cfg, flow, section, desc, false);
            }
            if (cfg.Simple)
            {
                ImGui.Spacing();
                if (ImGui.SmallButton("Show Every Card")) { cfg.Simple = false; cfg.Save(); }
                Tip("The search finds all of them either way. Settings, Simple View brings the short list back.");
            }
        }
        ImGui.EndChild();
        if (live) DrawFeed(cfg, flow, section);
    }

    // What really happened, newest first, always in view under the list.
    private void DrawFeed(Configuration cfg, FlowItem flow, Section section)
    {
        var here = plugin.Engine.Last;
        // It holds still while you point at it, so a new event doesn't move the one you are about to click.
        if (ImGui.IsWindowAppearing()) feedHeld = false;
        if (!feedHeld) feed = Feed.Latest(here);
        ImGui.Spacing();
        ImGui.TextColored(!here.LoggedIn ? Ui.Grey : feedHeld ? Ui.Amber : Ui.Green, feedHeld ? "PAUSED" : "LIVE");
        ImGui.SameLine();
        ImGui.TextColored(Ui.Grey, $"LAST {Feed.Max} EVENTS");
        ImGui.SameLine();
        ImGui.TextDisabled("  click one to add its card");
        ImGui.Separator();
        ImGui.BeginChild("addFeed", new Vector2(460, FeedRows * ImGui.GetTextLineHeightWithSpacing()), false);
        if (!here.LoggedIn) ImGui.TextDisabled("Shows up once you're logged in and Starflow is on.");
        else if (feed.Count == 0) ImGui.TextDisabled("Nothing in the last few minutes. Try an emote, or change zone.");
        for (var i = 0; here.LoggedIn && i < feed.Count; i++)
        {
            var line = feed[i];
            if (ImGui.Selectable($"{line.Text}##feed{i}"))
            {
                AddCard(cfg, flow, section, line.Type, line.Make(section));
                ImGui.CloseCurrentPopup();
            }
            Tip($"Adds: {line.Make(section).Label}");
            ImGui.SameLine(360);
            ImGui.TextDisabled(line.Ago);
        }
        feedHeld = here.LoggedIn && feed.Count > 0 && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
        ImGui.EndChild();
    }

    private void AddState(Configuration cfg, FlowItem flow, Section section, StateInfo state)
    {
        AddCard(cfg, flow, section, CardType.State).Value = state.Key;
        cfg.Save();
        ImGui.CloseCurrentPopup();
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static void Heading(string text)
    {
        ImGui.Spacing();
        ImGui.TextColored(Ui.Grey, text.ToUpperInvariant());
        ImGui.Separator();
    }

    private void AddRow(Configuration cfg, FlowItem flow, Section section, CardInfo desc, bool showGroup, string idSuffix = "")
    {
        if (ImGui.Selectable($"{desc.Label}##{desc.Type}{idSuffix}"))
        {
            AddCard(cfg, flow, section, desc.Type);
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine(170);
        ImGui.TextDisabled(showGroup && desc.Group.Length > 0 ? $"{desc.Hint}  ·  {desc.Group}" : desc.Hint);
    }

    private Card AddCard(Configuration cfg, FlowItem flow, Section section, string type, Card? ready = null)
    {
        var card = ready ?? Catalog.Make(section, type);
        flow.Cards.Add(card);
        selectedCard = card.Id;
        side = Side.Card;
        cfg.RecentCards.Remove(type);
        cfg.RecentCards.Insert(0, type);
        if (cfg.RecentCards.Count > 12) cfg.RecentCards.RemoveRange(12, cfg.RecentCards.Count - 12);
        cfg.Save();
        return card;
    }
}
