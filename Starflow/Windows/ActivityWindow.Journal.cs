using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The Journal tab: what Write in Journal cards wrote.
public sealed partial class ActivityWindow
{
    private string page = string.Empty;
    private string find = string.Empty;
    private bool sureJournal;

    public void ShowJournal(string? only = null)
    {
        page = only ?? string.Empty;
        openTab = "Journal";
        IsOpen = true;
    }

    private void DrawJournal()
    {
        string[] pages = [string.Empty, .. Journal.Pages];
        string[] names = ["All Pages", .. Journal.Pages];
        var index = Math.Max(0, Array.FindIndex(pages, p => p.Equals(page, StringComparison.OrdinalIgnoreCase)));
        ImGui.SetNextItemWidth(150);
        if (Ui.Combo("##page", ref index, names, names.Length)) { page = pages[index]; sureJournal = false; }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##find", "Search the journal", ref find, 60);
        var shown = JournalBook.Find(Journal.Lines, page, find).Reverse().ToList();
        ImGui.SameLine();
        if (ImGui.Button("Copy")) ImGui.SetClipboardText(string.Join('\n', shown.Select(l => $"{l.At:yyyy-MM-dd HH:mm}  {l.Text}")));
        Ui.Tip("Copies the lines shown. They can include names and messages, so check before you post them.");
        ImGui.SameLine();
        if (shown.Count > 0 && ImGui.Button(sureJournal ? $"Delete {shown.Count} Lines for Good" : "Delete These"))
        {
            if (sureJournal)
            {
                var gone = shown.ToHashSet();
                Journal.Remove(gone.Contains);
                shown.Clear();
            }
            sureJournal = !sureJournal;
        }
        Ui.Tip("Deletes the lines shown. This can't be undone.");
        ImGui.TextDisabled($"Written by Write in Journal cards, on this PC only. The last {JournalBook.Most:N0} lines are kept.");
        ImGui.Separator();
        foreach (var line in shown.Take(500))
        {
            ImGui.TextDisabled($"{line.At:d MMM HH:mm}");
            ImGui.SameLine();
            if (page.Length == 0) { ImGui.TextColored(Ui.Teal, line.Page); ImGui.SameLine(); }
            ImGui.TextWrapped(line.Text);
        }
        if (shown.Count > 500) ImGui.TextDisabled($"And {shown.Count - 500} older ones. Search to find them.");
        if (shown.Count == 0) ImGui.TextDisabled(Journal.Lines.Count == 0 ? "Nothing yet. Add a Write in Journal card to Do." : "Nothing matches.");
    }
}
