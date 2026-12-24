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

    public sealed class Entry
    {
        public string File { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> Needs { get; set; } = [];
        public string Author { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;

        public string Url => Folder + Uri.EscapeDataString(File);
        public string PageUrl => Page + "/" + Uri.EscapeDataString(File);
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
