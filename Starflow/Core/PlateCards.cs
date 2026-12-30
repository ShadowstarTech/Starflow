using System;
using System.Linq;
using System.Numerics;

namespace Starflow;

public sealed record PlateLine(string Text, Vector3? Color, Vector3? Glow);

// Names is who it is for, as a card's list of names. Icon is one of the game's small status icons, or 0.
// Own shows your own note on each of your regulars.
public sealed record PlateMark(string Names, string Note, uint Icon, Vector3? Color, Vector3? Glow, bool Own = false);

public sealed record PlatePart(string Part, Vector3? Color, Vector3? Glow);

// Cards that change nameplates, on your own screen only. No Dalamud types, so it can be tested. Plates draws them.
public static class PlateCards
{
    public const string Slot = "plate-";
    public const int TextMax = 60;
    public const string Named = "named", Known = "regulars";
    public const string HideTitle = "title", HideCompany = "company", HideIcon = "icon", ColorName = "color";
    public static readonly string[] PartKeys = [HideTitle, HideCompany, HideIcon, ColorName];
    public static readonly string[] PartNames = ["Hide My Title", "Hide My Free Company Tag", "Hide My Status Icon", "Color My Name"];

    // Who a highlight is on: the same choices as Player Action, or the names on the card.
    public static readonly string[] WhoKeys = ["who", "target", Named, Known, .. PlayerActs.WhoKeys.Where(k => k is not ("who" or "target"))];
    public static readonly string[] WhoNames = [PlayerActs.WhoNames[1], PlayerActs.WhoNames[0], "The Names I Pick", "Your Regulars", .. PlayerActs.WhoNames.Skip(2)];

    public static string Who(Card card) => Array.Find(WhoKeys, k => k == card.Option) ?? WhoKeys[0];

    public static string Part(Card card) => Array.Find(PartKeys, k => k == card.Option) ?? HideTitle;

    public static string? SlotOf(Card card) => card.Type switch
    {
        CardType.PlateLine or CardType.PlateMark => Slot + card.Id,
        CardType.PlatePart => Slot + Part(card),
        _ => null,
    };

    public static string Clean(string? text)
    {
        var plain = new string((text ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        return plain.Length <= TextMax ? plain : plain[..(char.IsHighSurrogate(plain[TextMax - 1]) ? TextMax - 1 : TextMax)].TrimEnd();
    }

    public static string? Gap(Card card) => card.Type switch
    {
        CardType.PlateLine => string.IsNullOrWhiteSpace(card.Value) ? "text" : null,
        CardType.PlateMark when Who(card) == Named && string.IsNullOrWhiteSpace(card.Extra) => "name",
        // Your notes are enough.
        CardType.PlateMark when Who(card) == Known => null,
        CardType.PlateMark => string.IsNullOrWhiteSpace(card.Value) && card.Number <= 0 && Titles.Colors(card.Detail) is (null, null) ? "color, icon, or note" : null,
        CardType.PlatePart when Part(card) == ColorName => Titles.Colors(card.Detail) is (null, null) ? "color" : null,
        _ => null,
    };

    public static string Chip(Card card) => card.Type switch
    {
        CardType.PlateLine => $"Nameplate Line {CardTable.Or(card.Value, "text")}",
        CardType.PlateMark => "Highlight " + (Who(card) == Named ? CardTable.Or(CardTable.Names(card), "who?") : WhoNames[Array.IndexOf(WhoKeys, Who(card))]),
        _ => PartNames[Array.IndexOf(PartKeys, Part(card))],
    };
}
