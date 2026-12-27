using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Only If, Ask a Question, Do Again, and timers.
public sealed partial class MainWindow
{
    private static readonly string[] IfKeys = [string.Empty, Branch.Text], IfNames = ["Something About You", "A Value"];
    private static readonly string[] IsKeys = [string.Empty, "not"], IsNames = ["This Is True", "This Is Not True"];
    private static readonly string[] TimerDoKeys = [string.Empty, Timers.Stop], TimerDoNames = ["Start", "Stop"];
    private static readonly string[] TimerKeys = [string.Empty, Timers.Running], TimerNames = ["It Ran Out", "It Is Running"];

    private void EditOnlyIf(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Look At", IfKeys, IfNames, v => (card.Option, card.Value, card.Extra) = (v, string.Empty, string.Empty), card.Option);
        Choice(cfg, "Go On If", IsKeys, IsNames, v => card.Not = v.Length > 0, card.Not ? "not" : string.Empty);
        if (card.Option == Branch.Text)
        {
            Text(cfg, "Value", v => card.Extra = v, card.Extra, "{job} or {answer}");
            Text(cfg, "Is", v => card.Value = v, card.Value, "WHM | SCH, >=50, or a word in it");
            TokenHint(card.Extra, here);
        }
        else EditState(cfg, card, here);
        ImGui.TextDisabled("Looked at once, when the list gets here. It covers the cards down to Otherwise, Either Way, or the next Only If.");
    }

    private void EditAsk(Configuration cfg, Card card, World here)
    {
        Text(cfg, "Question", v => card.Value = v, card.Value, "Change into your raid set?");
        Text(cfg, "Answers", v => card.Extra = v, card.Extra, "Yes | No");
        Tip($"Up to {Question.AnswersMax}, with a | between them.");
        TokenHint(Said(card), here);
        Seconds(cfg, "Wait For", Question.Limit(card) / 1000f, 5, Question.Most / 1000f, v => card.WaitMs = (int)MathF.Round(v * 1000));
        var first = card.Flag;
        if (ImGui.Checkbox($"Only \"{Question.Choices(card)[0]}\" Goes On", ref first)) { card.Flag = first; cfg.Save(); }
        ImGui.TextWrapped(card.Flag ? "Any other answer, or none in time, skips the rest of the list."
            : "Every answer goes on, and none in time skips the rest. Use Only If with {answer} to do something else for each.");
    }

    private static void EditAgain(Configuration cfg, Card card)
    {
        Seconds(cfg, "After", DoAgain.Gap(card) / 1000f, DoAgain.Least / 1000f, 3600, v => card.WaitMs = (int)MathF.Round(v * 1000));
        var limit = card.Number > 0;
        if (ImGui.Checkbox("Only So Many Times", ref limit)) { card.Number = limit ? 3 : 0; cfg.Save(); }
        if (limit)
        {
            var times = card.Number;
            ImGui.SetNextItemWidth(120);
            if (ImGui.InputInt("More Times", ref times)) { card.Number = Math.Clamp(times, 1, DoAgain.TimesMax); cfg.Save(); }
        }
        ImGui.TextWrapped(limit ? "Do starts over from the top this many more times. The cards below this one run after the last."
            : "Do starts over from the top until the flow stops. Cards below this one don't run. Run Once goes through the list one time.");
    }

    private static void EditTimerSet(Configuration cfg, Card card)
    {
        Choice(cfg, "Do", TimerDoKeys, TimerDoNames, v => card.Option = v, card.Option);
        Text(cfg, "Name", v => card.Value = v, card.Value, Timers.Usual);
        if (card.Option != Timers.Stop)
        {
            Seconds(cfg, "Length", Timers.Length(card) / 1000f, 1, Timers.MostMs / 1000f, v => card.WaitMs = (int)MathF.Round(v * 1000));
            var show = card.Flag;
            if (ImGui.Checkbox("Show It on Screen", ref show)) { card.Flag = show; cfg.Save(); }
        }
        ImGui.TextWrapped($"Use a Timer card in When to do something once it runs out. {{t:{Timers.Name(card.Value)}}} is the time left. It keeps counting while the game is closed.");
    }

    private void EditTimer(Configuration cfg, Card card)
    {
        Text(cfg, "Name", v => card.Value = v, card.Value, Timers.Usual);
        Choice(cfg, "True When", TimerKeys, TimerNames, v => card.Option = v, card.Option);
        if (card.Option != Timers.Running) StaysTrue(cfg, card);
        ImGui.TextDisabled("Start one with a Start a Timer card, or type /fl timer 10 Tea.");
    }

    private static bool FromMacro(string text, out List<FlowItem> flows, out string message)
    {
        var cards = MacroText.Read(text, Section.Do, out _);
        flows = cards.Count == 0 ? [] : [new FlowItem { Name = "From a Macro", Cards = cards }];
        message = cards.Count == 0 ? "No commands found in that macro." : string.Empty;
        return cards.Count > 0;
    }
}
