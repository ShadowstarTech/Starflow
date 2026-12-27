using System;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// How Many Times and In Order.
public sealed partial class MainWindow
{
    private static void EditSteps(Configuration cfg, Card card)
    {
        var times = card.Type == CardType.Times;
        if (times)
        {
            var count = Steps.Need(card);
            if (ImGui.InputInt("Times", ref count)) { card.Number = Math.Clamp(count, 2, 100); cfg.Save(); }
        }
        var within = (float)Steps.Window(card).TotalSeconds;
        if (Ui.Seconds("Within", ref within, 86400, 1, true)) { card.WaitMs = (int)Math.Round(within * 1000); cfg.Save(); }
        ImGui.TextWrapped(times
            ? "Counts each time the other cards here come true. When it has happened often enough the flow starts, and the count begins again."
            : "The cards above have to come true first, then the ones below, within this time. Drag cards to change what is above and below. Add another for a third step.");
        ImGui.TextDisabled("Counting starts when the flow is switched on. What is already true then doesn't count.");
        if (times) ImGui.TextDisabled("Cards for events stay true for a few seconds. Set Stays True For to 1 sec on them to count quick ones.");
    }
}
