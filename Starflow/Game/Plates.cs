using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.Gui.NamePlate;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using LuminaBuilder = Lumina.Text.SeStringBuilder;

namespace Starflow;

// Lines, highlights, and hidden parts on nameplates, through Dalamud's nameplate service. Only you see them.
// OwnNameplate has your title. It goes first, so a line lands above it.
internal static class Plates
{
    private static readonly SortedDictionary<string, PlateLine> lines = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, PlateMark> marks = [];
    private static readonly Dictionary<string, PlatePart> parts = [];
    private static bool listening;

    public static void Set(string slot, PlateLine line) => Put(lines, slot, line);
    public static void Set(string slot, PlateMark mark) => Put(marks, slot, mark);
    public static void Set(string slot, PlatePart part) => Put(parts, slot, part);

    public static void Drop(string slot)
    {
        if (lines.Remove(slot) | marks.Remove(slot) | parts.Remove(slot)) Changed();
    }

    public static void Clear()
    {
        if (lines.Count + marks.Count + parts.Count == 0) return;
        lines.Clear();
        marks.Clear();
        parts.Clear();
        Changed();
    }

    private static void Put<T>(IDictionary<string, T> all, string slot, T now) where T : class
    {
        if (all.TryGetValue(slot, out var was) && was.Equals(now)) return;
        all[slot] = now;
        Changed();
    }

    // Nothing listens while there is nothing to draw.
    private static void Changed()
    {
        var need = lines.Count + marks.Count + parts.Count > 0;
        if (need && !listening) Plugin.NamePlates.OnNamePlateUpdate += Update;
        else if (!need && listening) Plugin.NamePlates.OnNamePlateUpdate -= Update;
        listening = need;
        try { Plugin.NamePlates.RequestRedraw(); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Nameplates could not be redrawn"); }
    }

    private static void Update(INamePlateUpdateContext context, IReadOnlyList<INamePlateUpdateHandler> handlers)
    {
        try
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
            var pvp = Plugin.ClientState.IsPvP;
            foreach (var plate in handlers)
            {
                if (plate.NamePlateKind != NamePlateKind.PlayerCharacter) continue;
                if (plate.GameObjectId == me.GameObjectId) Mine(plate);
                else if (!pvp && marks.Count > 0) Theirs(plate);
            }
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "A nameplate could not be drawn"); }
    }

    private static void Mine(INamePlateUpdateHandler plate)
    {
        foreach (var part in parts.Values)
        {
            if (part.Part == PlateCards.HideTitle) plate.DisplayTitle = false;
            else if (part.Part == PlateCards.HideCompany) plate.RemoveFreeCompanyTag();
            else if (part.Part == PlateCards.HideIcon) { plate.RemoveStatusPrefix(); plate.NameIconId = 0; }
            else plate.NameParts.TextWrap = Wrap(part.Color, part.Glow);
        }
        if (lines.Count > 0) OnTop(plate, lines.Values.Select(l => Paint(l.Text, l.Color, l.Glow)));
    }

    private static void Theirs(INamePlateUpdateHandler plate)
    {
        if (plate.PlayerCharacter is not { } player) return;
        var name = player.Name.TextValue;
        var notes = new List<SeString>();
        foreach (var mark in marks.Values)
        {
            if (!Eval.Sender(name, mark.Names)) continue;
            if (mark.Icon != 0) plate.NameIconId = (int)mark.Icon;
            if (mark.Color is not null || mark.Glow is not null) plate.NameParts.TextWrap = Wrap(mark.Color, mark.Glow);
            var note = mark.Own && Regulars.Find(Plugin.Instance.Configuration.Venue.Regulars, name + "@" + (player.HomeWorld.ValueNullable?.Name.ToString() ?? string.Empty)) is { Note.Length: > 0 } known
                ? PlateCards.Clean(known.Note) : mark.Note;
            if (note.Length > 0) notes.Add(Paint(note, mark.Color, mark.Glow));
        }
        if (notes.Count > 0) OnTop(plate, notes);
    }

    // There is no part of its own above everything, so the lines go in front of whatever comes first.
    private static void OnTop(INamePlateUpdateHandler plate, IEnumerable<SeString> text)
    {
        var top = new SeString();
        foreach (var line in text) top.Append(line).Append(new NewLinePayload());
        if (plate.DisplayTitle && plate.IsPrefixTitle && (plate.TitleParts.Text ?? plate.Title).TextValue.Length > 0) plate.TitleParts.LeftQuote = top.Append("《");
        else if (plate.StatusPrefix.Payloads.Count > 0) plate.StatusPrefix = top.Append(plate.StatusPrefix);
        else plate.NameParts.TextWrap = plate.NameParts.TextWrap is { } wrap ? (top.Append(wrap.Item1), wrap.Item2) : (top, new SeString());
    }

    private static (SeString, SeString) Wrap(Vector3? color, Vector3? glow)
    {
        var (before, after) = (new LuminaBuilder(), new LuminaBuilder());
        if (color is { } c) before.PushColorRgba(new Vector4(c, 1));
        if (glow is { } g) before.PushEdgeColorRgba(new Vector4(g, 1));
        if (glow is not null) after.PopEdgeColor();
        if (color is not null) after.PopColor();
        return (SeString.Parse(before.ToArray()), SeString.Parse(after.ToArray()));
    }

    internal static SeString Paint(string text, Vector3? color, Vector3? glow)
    {
        var line = new LuminaBuilder();
        if (color is { } c) line.PushColorRgba(new Vector4(c, 1));
        if (glow is { } g) line.PushEdgeColorRgba(new Vector4(g, 1));
        line.Append(text);
        if (glow is not null) line.PopEdgeColor();
        if (color is not null) line.PopColor();
        return SeString.Parse(line.ToArray());
    }

    // ---------- the cards ----------

    public static ActResult Run(Card card, World world)
    {
        var slot = PlateCards.SlotOf(card)!;
        if (!Show(card, world, out var error)) return new ActResult(false, error);
        return new ActResult(true, PlateCards.Chip(card), slot, string.Empty);
    }

    // Also while its flow is on, so the words and the player stay right.
    public static bool Show(Card card, World world, out string error)
    {
        error = string.Empty;
        var slot = PlateCards.SlotOf(card)!;
        var (color, glow) = Titles.Colors(card.Type == CardType.PlateLine ? card.Extra : card.Detail);
        var text = PlateCards.Clean(Tokens.Fill(card.Value, world));
        switch (card.Type)
        {
            case CardType.PlatePart:
                Set(slot, new PlatePart(PlateCards.Part(card), color, glow));
                return true;
            case CardType.PlateLine:
                if (text.Length == 0) { error = "There is no text to show."; Drop(slot); return false; }
                Set(slot, new PlateLine(text, color, glow));
                return true;
        }
        var names = card.Extra;
        if (PlateCards.Who(card) == PlateCards.Known)
        {
            names = Regulars.Names(world.Venue.Regulars);
            if (names.Length == 0) { error = "You have no regulars yet. Add them in the Venue window."; Drop(slot); return false; }
            Set(slot, new PlateMark(names, text, (uint)Math.Max(0, card.Number), color, glow, true));
            return true;
        }
        if (PlateCards.Who(card) != PlateCards.Named)
        {
            if (PlayerActs.Find(new Card { Extra = PlateCards.Who(card) }, world, out error) is not { } who)
            {
                // Your target can be nobody for a while. The next one gets it.
                if (PlateCards.Who(card) == "target") Drop(slot);
                return false;
            }
            names = "=" + who.Name;
        }
        Set(slot, new PlateMark(names, text, (uint)Math.Max(0, card.Number), color, glow));
        return true;
    }
}
