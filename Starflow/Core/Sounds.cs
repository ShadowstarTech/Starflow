using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// What the Sound card can play: a chat sound, one of the game's menu sounds, or a file of your own.
// No Dalamud types, so it can be tested.
public static class Sounds
{
    public const string Chat = "chat", Ui = "ui", File = "file", Stop = "stop";
    public static readonly string[] Keys = [Chat, Ui, File, Stop];
    public static readonly string[] Names = ["Chat Sound", "Game Menu Sound", "Your Own File", "Stop Your Files"];

    public static readonly string[] Endings = [".wav", ".mp3", ".wma"];
    public const int VolumeUsual = 60;

    // The game's menu sounds by number, as its own sound file lists them. Left out: two that loop until something
    // stops them (19, 21), two empty ones (56, 72), and 37 to 52, which are the chat sounds.
    public static readonly IReadOnlyList<int> Menu = Enumerable.Range(1, 79).Where(n => n is not (19 or 21 or 56 or 72 or (>= 37 and <= 52))).ToList();

    // Older cards have no kind saved. Those are chat sounds.
    public static string Kind(Card card) => Array.Find(Keys, k => k.Equals((card.Option ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) ?? Chat;

    // A path says who you are and what is on your PC, so it stays out of anything shared.
    public static bool HasPath(Card card) => card.Type == CardType.Sound && Kind(card) == File && (!string.IsNullOrWhiteSpace(card.Value) || card.More is { Count: > 0 });

    public static void Change(Card card, string kind)
    {
        card.Option = kind;
        card.Value = string.Empty;
        RandomPick.Off(card);
        card.Number = kind switch { File => VolumeUsual, Ui => 23, _ => 1 };
    }

    public static string? Gap(Card card) => Kind(card) switch
    {
        Chat => card.Number is < 1 or > 16 ? "sound from 1 to 16" : null,
        Ui => Menu.Contains(card.Number) ? null : "menu sound",
        File => string.IsNullOrWhiteSpace(card.Value) ? "sound file" : Problem(card.Value) is null ? null : "sound file on this PC (.wav, .mp3, or .wma)",
        _ => null,
    };

    public static string Chip(Card card) => Kind(card) switch
    {
        Ui => Own.TryGetValue(card.Number, out var own) ? $"Sound: {own}" : $"Menu Sound {card.Number}",
        File => $"Sound {(string.IsNullOrWhiteSpace(card.Value) ? "File" : FileName(card.Value))}",
        Stop => "Stop Your Sound Files",
        _ => $"Sound <se.{card.Number}>",
    };

    // Your own names for the menu sounds, by number. Kept in Settings, so they stay on this PC.
    public static Dictionary<int, string> Own { get; set; } = [];
    public const int NameMost = 30;

    public static void Name(int number, string name)
    {
        var clean = name.Replace('|', ' ').Trim();
        if (clean.Length == 0) Own.Remove(number);
        else Own[number] = clean.Length > NameMost ? clean[..NameMost] : clean;
    }

    public static string MenuName(int number) => Own.TryGetValue(number, out var own) ? $"{number}, {own}" : number switch { 23 => "23, a window opens", 24 => "24, a window closes", _ => number.ToString() };

    public static int Volume(Card card) => Math.Clamp(card.Number, 0, 100);

    // Why a path can't be played, without looking at the disk. Only a full path on a drive: an address on a network
    // would let a flow from someone else reach out from this PC.
    public static string? Problem(string? path)
    {
        var text = (path ?? string.Empty).Trim();
        if (text.Length < 4 || !char.IsAsciiLetter(text[0]) || text[1] != ':' || text[2] is not ('\\' or '/')) return "Pick a file on this PC, with its full path.";
        if (text.Any(c => c is '"' or '<' or '>' or '|' or '*' or '?' || char.IsControl(c)) || text.IndexOf(':', 2) >= 0) return "That is not a file path.";
        return Endings.Any(e => text.EndsWith(e, StringComparison.OrdinalIgnoreCase)) ? null : "Only .wav, .mp3, and .wma files.";
    }

    public static string FileName(string path) => path.Trim().Split('\\', '/')[^1];
}
