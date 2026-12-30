using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Starflow;

// index.json in the repo's flows folder. No Dalamud types here, so tests can read it.
public static class SharedIndex
{
    public const string Folder = "https://raw.githubusercontent.com/ShadowstarTech/Starflow/star/flows/";
    public const string Page = "https://github.com/ShadowstarTech/Starflow/tree/star/flows";

    // Headings in the list, in this order. tools/flows.py has the same names.
    public static readonly string[] Groups = ["Alerts", "Status", "Social", "Duties", "Sound and Display", "Looks", "Travel", "More"];

    // What Get Started asks about, in this order, and the line under each.
    public static readonly (string Name, string About)[] Topics =
    [
        ("Messages", "Tells, invites, and friends you'd rather not miss."),
        ("Duty Pops", "Hear the queue and ready checks, and show as busy inside."),
        ("Raiding", "Raid night, health, and less on screen."),
        ("Meeting People", "Emotes, friends nearby, and who is looking at you."),
        ("Role Play and Venues", "Your status, comment, title, and lights at a venue."),
        ("Music and Sound", "Softer at home, at night, and near bards."),
        ("Outfits and Minions", "A look for the weather or the hour, and a random minion."),
        ("Crafting and Fishing", "Bites, melding, and quiet while you craft."),
        ("Travel and Home", "Zone names, and a nudge to visit your house and garden."),
        ("Party Finder", "Keeps your recruitment text, and says when you're full."),
    ];

    public static List<Entry> InTopic(IReadOnlyList<Entry> list, string topic) => [.. list.Where(e => e.Topic.Equals(topic, StringComparison.OrdinalIgnoreCase))];

    // Flows that use plugins the player has on, without the ones they already added.
    public static List<Entry> ForPlugins(IReadOnlyList<Entry> list, Func<string, bool> isOn, IReadOnlyList<FlowItem> have) =>
        [.. list.Where(e => e.Needs.Count > 0 && e.Needs.All(isOn) && !have.Any(f => f.SharedFrom == e.File))];

    public sealed class Entry
    {
        public string File { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> Needs { get; set; } = [];
        public string Author { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        // The Get Started topic it belongs to, or blank.
        public string Topic { get; set; } = string.Empty;
        // Changes when the file does, so a flow added earlier can tell there is a newer version.
        public string Mark { get; set; } = string.Empty;
        // How many flows the file holds.
        public int Flows { get; set; } = 1;

        public string Url => Folder + Uri.EscapeDataString(File);
        public string PageUrl => Page + "/" + Uri.EscapeDataString(File);
    }

    // tools/flows.py works it out the same way.
    public static string Mark(string code) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(code.Trim())))[..10];

    // The listing of a flow you added, when it has changed since. Null when it hasn't, or when it isn't listed.
    public static Entry? Newer(IReadOnlyList<Entry> list, FlowItem flow) =>
        flow.SharedFrom is not { Length: > 0 } file ? null
        : list.FirstOrDefault(e => e.File.Equals(file, StringComparison.OrdinalIgnoreCase) && e.Mark.Length > 0 && e.Mark != flow.SharedMark);

    // Puts the new version into a flow you have. It keeps its place in your list, and comes back switched off.
    public static void Update(FlowItem mine, FlowItem newer, string mark)
    {
        var copy = new List<FlowItem> { newer };
        if (!Share.TryRead(Share.All(copy), out copy, out _)) return;
        FlowSwitch.Renew(copy);
        var from = copy[0];
        foreach (var card in from.Cards) FlowSwitch.Retarget(card, t => t == from.Id ? mine.Id : t);
        (mine.Name, mine.Notes, mine.Cards, mine.Mode, mine.OnStop) = (from.Name, from.Notes, from.Cards, from.Mode, from.OnStop);
        (mine.WhenJoin, mine.UntilJoin, mine.HoldSec, mine.LingerSec, mine.CooldownSec, mine.IgnoreQuiet) =
            (from.WhenJoin, from.UntilJoin, from.HoldSec, from.LingerSec, from.CooldownSec, from.IgnoreQuiet);
        mine.SharedMark = mark;
        mine.Enabled = false;
    }

    private static readonly JsonSerializerOptions Opt = new() { PropertyNameCaseInsensitive = true };

    // Plain file names only, sorted by name. Anything pointing outside the folder is dropped.
    public static List<Entry> Parse(string text)
    {
        var list = JsonSerializer.Deserialize<List<Entry>>(text, Opt) ?? [];
        list.RemoveAll(e => string.IsNullOrWhiteSpace(e.File) || e.File.Contains('/') || e.File.Contains('\\') || e.File.Contains(".."));
        foreach (var e in list)
        {
            if (string.IsNullOrWhiteSpace(e.Name)) e.Name = e.File;
            e.Needs ??= [];
            e.Topic ??= string.Empty;
            e.Mark ??= string.Empty;
            // A list that is newer or older than this Starflow can hold a heading it doesn't know.
            e.Group = Array.Find(Groups, g => g.Equals(e.Group?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Groups[^1];
        }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    // Flows that hold every word of the search, in the name, description, heading, author, or a plugin they need.
    public static List<Entry> Search(IReadOnlyList<Entry> list, string? text)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. list.Where(e =>
        {
            var all = $"{e.Name} {e.Description} {e.Group} {e.Author} {string.Join(' ', e.Needs)}";
            return Array.TrueForAll(words, w => all.Contains(w, StringComparison.OrdinalIgnoreCase));
        })];
    }
}
