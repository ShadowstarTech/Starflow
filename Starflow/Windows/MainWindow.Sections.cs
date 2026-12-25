using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// When, Do, Until, and After, and the cards in them.
public sealed partial class MainWindow
{
    private string copyMessage = string.Empty;
    // The card you copied. It stays until the game closes or you copy another, and works in every flow.
    private Card? copied;
    private const string DragCard = "FLOW_CARD";
    // The card being dragged, and the flow it is in.
    private Card? dragCard;

    private void DrawSection(Configuration cfg, FlowItem flow, Section section, List<(Vector2 Top, Vector2 Bottom)> boxes)
    {
        ImGui.PushID((int)section);
        var cards = flow.In(section);
        var engine = plugin.Engine;
        var world = engine.Last;
        var condition = section is Section.When or Section.Until;

        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var pad = ImGui.GetStyle().FramePadding;
        ImGui.SetCursorScreenPos(start + pad);
        ImGui.BeginGroup();

        ImGui.TextUnformatted(section.ToString());
        if (condition && cards.Count > 1)
        {
            NextButton("Any of These");
            var join = section == Section.Until ? flow.UntilJoin : flow.WhenJoin;
            if (ImGui.SmallButton(join == Join.All ? "All of These" : "Any of These"))
            {
                var flip = join == Join.All ? Join.Any : Join.All;
                if (section == Section.Until) flow.UntilJoin = flip;
                else flow.WhenJoin = flip;
                cfg.Save();
            }
            Ui.Tip("Click to switch between all and any.");
        }
        if (!condition && cards.Count > 1)
        {
            var mode = Picks.Mode(cards);
            NextButton(mode);
            if (ImGui.SmallButton(mode))
            {
                var pick = mode == "All of These" ? Picks.Groups[0] : string.Empty;
                foreach (var card in cards) card.Pick = pick;
                cfg.Save();
            }
            Ui.Tip("Click to run every card, or one at random each time.");
        }
        if (condition && cards.Count > 0 && world.Known)
        {
            Next(ImGui.CalcTextSize("False Now").X);
            var whole = Eval.SectionMatches(flow, section, world);
            ImGui.TextColored(whole ? Green : Ui.Grey, whole ? "True Now" : "False Now");
        }
        NextButton("+ Add");
        if (ImGui.SmallButton("+ Add"))
        {
            addSearch = string.Empty;
            ImGui.OpenPopup("add");
        }
        if (ImGui.BeginPopup("add"))
        {
            DrawAddList(cfg, flow, section, condition);
            ImGui.EndPopup();
        }
        if (copied is not null && CardMoves.Fits(copied, section))
        {
            NextButton("+ Paste");
            if (ImGui.SmallButton("+ Paste")) Picked(cfg, CardMoves.Paste(flow, copied, section));
            Ui.Tip($"Adds a copy of {copied.Title}.");
        }

        if (cards.Count == 0)
        {
            ImGui.TextDisabled(section switch
            {
                Section.When => "Empty, so the flow stays off.",
                Section.Until => "Empty. The flow stops when When goes false.",
                Section.Do => "Empty. Nothing runs when the flow starts.",
                _ => "Empty. Revert still puts things back.",
            });
        }

        var right = start.X + width - pad.X * 2;
        for (var i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            var chipWidth = ChipWidth(ChipText(card), condition, i, cards.Count);
            if (i > 0)
            {
                ImGui.SameLine();
                if (ImGui.GetCursorScreenPos().X + chipWidth > right) ImGui.NewLine();
            }
            Chip(cfg, flow, card, condition, world, i, cards.Count);
            DropOnChip(cfg, flow, section, card, i + 1 < cards.Count ? cards[i + 1] : null);
        }

        ImGui.EndGroup();
        var max = ImGui.GetItemRectMax();
        var min = start;
        var bottom = new Vector2(start.X + width, max.Y + pad.Y);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRect(min, bottom, ImGui.GetColorU32(ImGuiCol.Border), 4f);
        DropOnSection(cfg, flow, section, min, bottom);
        ImGui.SetCursorScreenPos(new Vector2(start.X, bottom.Y));
        ImGui.Dummy(new Vector2(width, 18));
        boxes.Add((new Vector2(min.X + width * 0.5f, min.Y), new Vector2(min.X + width * 0.5f, bottom.Y)));
        ImGui.PopID();
    }

    // A card in a random pick starts with its letter.
    private static string ChipText(Card card) => Picks.Group(card) is { Length: > 0 } group ? $"{group}? {card.Title}" : card.Title;

    private static float ChipWidth(string label, bool condition, int index, int count)
    {
        var style = ImGui.GetStyle();
        var small = ImGui.CalcTextSize("x").X + style.FramePadding.X * 2 + 2;
        var dot = condition ? Ui.DotWidth + 4 : 0;
        var toggle = ImGui.GetTextLineHeight() + 4;
        var arrows = (index > 0 ? 1 : 0) + (index < count - 1 ? 1 : 0);
        return toggle + dot + ImGui.CalcTextSize(label).X + style.FramePadding.X * 2 + small * (arrows + 1) + style.ItemSpacing.X * 2;
    }

    // [● name][<][>][x]. The dot fills when the condition is true right now. "not" leads the name when negated.
    // Arrows show only where the card can move. Right-click for the same controls, Not, Copy, Duplicate, and Move to the other section.
    // Everything on a long list, for hovering a card that only says "Any of 12".
    private static string ListText(Card card)
    {
        return ListText(card, ListField.Value) + ListText(card, ListField.Extra) + ListText(card, ListField.Detail);
    }

    private static string ListText(Card card, ListField at)
    {
        const int most = 40;
        var random = !CardType.IsCondition(card.Type) && at == ListField.Value;
        if ((random || at != ListField.Value) && SavedLists.Kind(card, at).Length == 0) return string.Empty;
        var parts = SavedLists.Get(card, at);
        var named = SavedLists.NameOf(card, at).Length > 0;
        if (parts.Count < (random ? 2 : named ? 1 : 4)) return string.Empty;
        Func<string, string>? name = card.Type switch
        {
            _ when at != ListField.Value => null,
            CardType.Zone => Eval.ZoneLabel,
            CardType.Duty or CardType.DutyMoment => Eval.DutyLabel,
            CardType.State => StateTable.Label,
            CardType.FlowState => FlowSwitch.Name,
            CardType.Sound => Sounds.FileName,
            _ => null,
        };
        return $"\n\n{(random ? "One" : at == ListField.Value && card.All ? "All" : "Any")} of these:\n- " + string.Join("\n- ", parts.Take(most).Select(p => ValueList.Name(p, name)))
            + (parts.Count > most ? $"\nand {parts.Count - most} more" : string.Empty);
    }

    private void Chip(Configuration cfg, FlowItem flow, Card card, bool condition, World world, int index, int count)
    {
        ImGui.PushID(card.Id);
        ImGui.BeginGroup();

        // Small on/off box. Off keeps the card in the flow but skips it.
        var on = !card.Off;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(1, 1));
        var boxY = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(boxY + (ImGui.GetFrameHeight() - ImGui.GetTextLineHeight() - 2) * 0.5f);
        if (ImGui.Checkbox("##on", ref on)) { card.Off = !on; cfg.Save(); }
        ImGui.PopStyleVar();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(card.Off ? "Off: skipped. Tick to switch it back on." : "On. Untick to skip this card without deleting it.");
        ImGui.SameLine(0, 4);
        ImGui.SetCursorPosY(boxY);

        if (condition)
        {
            var live = !card.Off && world.Known && Eval.CardMatches(card, world);
            Ui.Dot(live, plugin.Engine.PretendLeft(card.Id) > 0 ? Teal : live ? Green : Ui.Grey, ImGui.GetFrameHeight());
            ImGui.SameLine(0, 4);
        }

        var error = card.Off ? null : plugin.Engine.Error(card.Id);
        var missing = !card.Off && Catalog.Missing(card) is not null;
        var selected = card.Id == selectedCard;
        var colors = 0;
        if (selected) { ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive)); colors++; }
        if (card.Off) { ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled)); colors++; }
        else if (error is not null || missing) { ImGui.PushStyleColor(ImGuiCol.Text, error is not null ? Red : Amber); colors++; }
        if (ImGui.Button(ChipText(card) + "##chip")) { selectedCard = card.Id; side = Side.Card; }
        if (colors > 0) ImGui.PopStyleColor(colors);
        if (ImGui.BeginDragDropSource())
        {
            dragCard = card;
            ImGui.SetDragDropPayload(DragCard, ReadOnlySpan<byte>.Empty, ImGuiCond.None);
            ImGui.TextUnformatted(card.Title);
            ImGui.TextDisabled($"Drop it in {card.Section} or {CardMoves.Other(card.Section)}.");
            ImGui.EndDragDropSource();
        }
        if (card.Off) Strike(ChipText(card));
        if (ImGui.IsItemHovered())
        {
            var key = Catalog.Key(card.Section, index);
            if (!string.IsNullOrWhiteSpace(card.Note)) key += " · " + card.Label;
            var list = ListText(card);
            if (card.Off) ImGui.SetTooltip($"{key} is off and skipped. Tick the box or right-click to switch it on.");
            else if (error is not null) ImGui.SetTooltip($"{key}: {error}");
            else if (missing) ImGui.SetTooltip($"{key} needs a {Catalog.Missing(card)}");
            else ImGui.SetTooltip(key + (condition ? " · drag to move, right-click for more" : " · drag to move, right-click for more") + list);
        }
        if (ImGui.BeginPopupContextItem("chip"))
        {
            if (ImGui.Selectable(card.Off ? "Switch On" : "Switch Off")) { card.Off = !card.Off; cfg.Save(); }
            if (condition && ImGui.Selectable(card.Not ? "Remove Not" : "Set to Not")) { card.Not = !card.Not; cfg.Save(); }
            if (condition)
            {
                var left = plugin.Engine.PretendLeft(card.Id);
                if (ImGui.Selectable(left > 0 ? $"Stop Pretending ({Timing.Say(Math.Ceiling(left))} Left)" : "Pretend It's True for a Minute")) plugin.Engine.Pretend(card);
                Tip("To see what the flow does without waiting for the real thing. The flow has to be on.");
            }
            if (!condition && ImGui.Selectable(Picks.Group(card).Length > 0 ? "Run Every Time" : "Add to the Random Pick"))
            {
                card.Pick = Picks.Group(card).Length > 0 ? string.Empty : Picks.Groups[0];
                cfg.Save();
            }
            ImGui.Separator();
            if (ImGui.Selectable("Copy")) copied = card.Copy();
            if (ImGui.Selectable("Duplicate")) Picked(cfg, CardMoves.Duplicate(flow, card));
            var other = CardMoves.Other(card.Section);
            if (ImGui.Selectable($"Move to {other}")) { CardMoves.MoveTo(flow, card, other); cfg.Save(); }
            if (index > 0 && ImGui.Selectable("Move Left")) Move(cfg, flow, card, -1);
            if (index < count - 1 && ImGui.Selectable("Move Right")) Move(cfg, flow, card, 1);
            ImGui.Separator();
            if (ImGui.Selectable("Delete")) Remove(cfg, flow, card);
            ImGui.EndPopup();
        }

        if (index > 0)
        {
            ImGui.SameLine(0, 2);
            if (ImGui.SmallButton("<")) Move(cfg, flow, card, -1);
        }
        if (index < count - 1)
        {
            ImGui.SameLine(0, 2);
            if (ImGui.SmallButton(">")) Move(cfg, flow, card, 1);
        }
        ImGui.SameLine(0, 2);
        if (ImGui.SmallButton("x")) Remove(cfg, flow, card);
        ImGui.EndGroup();
        ImGui.PopID();
    }

    // Dropping on the left half of a card goes before it, and on the right half after it.
    private void DropOnChip(Configuration cfg, FlowItem flow, Section section, Card card, Card? following)
    {
        if (dragCard is null || !CardMoves.Fits(dragCard, section) || !ImGui.BeginDragDropTarget()) return;
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var after = ImGui.GetMousePos().X > (min.X + max.X) * 0.5f;
        var payload = ImGui.AcceptDragDropPayload(DragCard, ImGuiDragDropFlags.AcceptBeforeDelivery | ImGuiDragDropFlags.AcceptNoDrawDefaultRect);
        if (!payload.IsNull)
        {
            var x = after ? max.X + 2 : min.X - 3;
            ImGui.GetWindowDrawList().AddLine(new Vector2(x, min.Y), new Vector2(x, max.Y), ImGui.GetColorU32(Teal), 2.5f);
            if (payload.IsDelivery()) Drop(cfg, flow, section, after ? following : card);
        }
        ImGui.EndDragDropTarget();
    }

    // Anywhere else in a section's box: at the end.
    private void DropOnSection(Configuration cfg, FlowItem flow, Section section, Vector2 min, Vector2 max)
    {
        if (dragCard is null || !CardMoves.Fits(dragCard, section)) return;
        if (!ImGuiP.BeginDragDropTargetCustom(new ImRect(min, max), ImGui.GetID("drop"))) return;
        if (!ImGui.AcceptDragDropPayload(DragCard, ImGuiDragDropFlags.None).IsNull) Drop(cfg, flow, section, null);
        ImGui.EndDragDropTarget();
    }

    private void Drop(Configuration cfg, FlowItem flow, Section section, Card? next)
    {
        if (dragCard is not null && CardMoves.Place(flow, dragCard, section, next)) cfg.Save();
        dragCard = null;
    }

    // A line through the last button's label, for cards that are switched off.
    private static void Strike(string label)
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var pad = ImGui.GetStyle().FramePadding.X;
        var textWidth = Math.Min(ImGui.CalcTextSize(label).X, max.X - min.X - pad * 2);
        var y = (min.Y + max.Y) * 0.5f;
        ImGui.GetWindowDrawList().AddLine(new Vector2(min.X + pad, y), new Vector2(min.X + pad + textWidth, y), ImGui.GetColorU32(ImGuiCol.TextDisabled), 1.5f);
    }

    // Saves a new card and opens it on the right.
    private void Picked(Configuration cfg, Card? card)
    {
        if (card is null) return;
        selectedCard = card.Id;
        side = Side.Card;
        cfg.Save();
    }

    private void Remove(Configuration cfg, FlowItem flow, Card card)
    {
        flow.Cards.Remove(card);
        if (selectedCard == card.Id) selectedCard = null;
        cfg.Save();
    }

    private static void Move(Configuration cfg, FlowItem flow, Card card, int delta)
    {
        var section = flow.In(card.Section);
        var at = section.IndexOf(card);
        if (at + delta < 0 || at + delta >= section.Count) return;
        var swap = section[at + delta];
        var i = flow.Cards.IndexOf(card);
        var j = flow.Cards.IndexOf(swap);
        (flow.Cards[i], flow.Cards[j]) = (flow.Cards[j], flow.Cards[i]);
        cfg.Save();
    }

    private void Add(Configuration cfg, FlowItem flow)
    {
        cfg.Flows.Add(flow);
        cfg.Save();
        OpenFlow(flow.Id);
    }

    private static void Tip(string text) => Ui.Tip(text);
}
