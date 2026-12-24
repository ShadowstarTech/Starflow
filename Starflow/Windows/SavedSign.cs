using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Saved, Saving, or Not Saved. A button, so a click saves right away and checks the file again.
internal static class SavedSign
{
    public static void Draw(Configuration cfg)
    {
        var saver = cfg.Saver;
        var (text, color) = saver.State switch
        {
            SaveState.Failed => ("Not Saved", Ui.Red),
            SaveState.Waiting => ("Saving", Ui.Grey),
            _ => ("Saved", Ui.Green),
        };
        // One width for all three, so the row doesn't move.
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        var clicked = ImGui.Button(text + "###saved", new Vector2(Ui.ButtonWidth("Not Saved"), 0));
        ImGui.PopStyleColor();
        Ui.Tip(saver.State switch
        {
            SaveState.Failed => $"Your last changes aren't on disk yet: {saver.Error}\nThey still work for now, and Starflow keeps trying. Click to try right away.",
            SaveState.Waiting => "Saving in a moment.",
            _ when saver.At is { } at => $"Saved at {at:HH:mm:ss}, and the file was checked. Changes save on their own. Click to save again.",
            _ => "Nothing has changed since Starflow loaded. Changes save on their own. Click to save anyway.",
        });
        if (clicked) saver.Write(SaveKeeper.Now);
    }
}
