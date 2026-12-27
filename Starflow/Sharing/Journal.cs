using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Starflow;

// What Write in Journal cards wrote. It is a text file in Starflow's own folder, on this PC only.
internal static class Journal
{
    private static List<JournalLine>? lines;

    public static string Path => System.IO.Path.Combine(Plugin.PluginInterface.ConfigDirectory.FullName, "journal.txt");

    public static IReadOnlyList<JournalLine> Lines => lines ??= Load();
    public static IEnumerable<string> Pages => Lines.Select(l => l.Page).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);

    public static ActResult Add(string page, string text)
    {
        if (text.Length == 0) return new ActResult(false, "The text came out blank, so nothing was written.");
        var line = new JournalLine(DateTime.Now, page, JournalBook.Clean(text, JournalBook.TextMax));
        _ = Lines;
        Plugin.PluginInterface.ConfigDirectory.Create();
        if (lines!.Count >= JournalBook.Most)
        {
            // Makes room for a while, so the whole file isn't written again for every line.
            lines.RemoveRange(0, JournalBook.Most / 10);
            lines.Add(line);
            Save();
        }
        else
        {
            File.AppendAllText(Path, JournalBook.Write(line) + Environment.NewLine);
            lines.Add(line);
        }
        return new ActResult(true, $"{page}: {line.Text}");
    }

    public static void Remove(Predicate<JournalLine> which)
    {
        _ = Lines;
        if (lines!.RemoveAll(which) > 0) Save();
    }

    // To a second file first, so a crash in the middle leaves the old one whole.
    private static void Save()
    {
        var fresh = Path + ".new";
        File.WriteAllLines(fresh, lines!.Select(JournalBook.Write));
        File.Move(fresh, Path, true);
    }

    private static List<JournalLine> Load()
    {
        try { return File.Exists(Path) ? [.. File.ReadLines(Path).Select(JournalBook.Read).OfType<JournalLine>()] : []; }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "The journal could not be read");
            return [];
        }
    }
}
