using System;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Cards about the cards beside them: How Many Times, In Order, Or, and Every So Often.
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

    private static void EditOr(FlowItem flow, Card card)
    {
        ImGui.TextWrapped("The cards above this, or the ones below, are enough. Drag cards to change the sides, and add another Or for a third side.");
        var join = card.Section == Section.Until ? flow.UntilJoin : flow.WhenJoin;
        if (join == Join.Any) Ui.Wrapped(Amber, "This section already needs any one card, so Or changes nothing here. Set it to All to use it.");
        else ImGui.TextDisabled("Each side needs all of its own cards.");
    }

    private static void EditEvery(Configuration cfg, Card card)
    {
        var every = (float)Repeats.Length(card).TotalSeconds;
        if (Ui.Seconds("Every", ref every, 86400, 5, true)) { card.WaitMs = (int)Math.Round(every * 1000); cfg.Save(); }
        StaysTrue(cfg, card);
        ImGui.TextWrapped(card.Section == Section.Until
            ? "Ends the flow when it has been on this long."
            : "The time runs while the other cards here are true, and starts over when they stop. On its own it runs for as long as the flow is on.");
    }
}
