using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the alert cards and the Answer card.
public sealed partial class MainWindow
{
    private bool EditAlertCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Notice:
                Text(cfg, "Text", v => card.Value = v, card.Value, "Entered {zone}");
                Choice(cfg, "Style", AlertCards.NoticeKeys, AlertCards.NoticeNames, v => card.Option = v, card.Option);
                var tag = card.Flag;
                if (ImGui.Checkbox("Start with [Starflow]", ref tag)) { card.Flag = tag; cfg.Save(); }
                TokenHint(card.Value, here);
                ImGui.TextDisabled("Only you see it. To say something in a channel, use a Command card such as /p or /fc.");
                if (!cfg.NotifyInChat) Ui.Wrapped(Amber, "Chat Notices is off in Settings, so this prints nothing.");
                return true;
            case CardType.Toast:
                Text(cfg, "Text", v => card.Value = v, card.Value, "{tellsender} sent you a tell");
                Choice(cfg, "Style", AlertCards.ToastKeys, AlertCards.ToastNames, v => card.Option = v, card.Option);
                if (ImGui.SmallButton("Test##toast")) Alerts.Toast(Tokens.Fill(card.Value, here), card.Option);
                TokenHint(card.Value, here);
                return true;
            case CardType.Banner:
                Text(cfg, "Text", v => card.Value = v, card.Value, "Welcome to {zone}");
                Choice(cfg, "Color", AlertCards.BannerKeys, AlertCards.BannerNames, v => card.Option = v, card.Option);
                Int(cfg, "Seconds", card.Number <= 0 ? 4 : card.Number, v => card.Number = Math.Clamp(v, 1, 30));
                if (ImGui.SmallButton("Test##banner")) Banner.Show(Tokens.Fill(card.Value, here), card.Option, card.Number);
                TokenHint(card.Value, here);
                ImGui.TextDisabled("Only you see it. Clicks go through it, and it hides with the rest of the UI.");
                return true;
            case CardType.Flash:
                ImGui.TextWrapped("Flashes the game's taskbar button when the game is behind another window. Does nothing while you are looking at the game.");
                return true;
            case CardType.Sound:
            {
                var effect = Math.Clamp(card.Number, 1, 16);
                if (ImGui.SliderInt("Sound", ref effect, 1, 16, "<se.%d>")) { card.Number = effect; cfg.Save(); }
                ImGui.SameLine();
                if (ImGui.SmallButton("Play")) Alerts.Sound(effect);
                ImGui.TextDisabled("Plays only for you.");
                ImGui.TextDisabled($"For others to hear it, use a Command card that sends <se.{effect}> in party or a linkshell.");
                return true;
            }
            case CardType.Answer:
                EditAnswer(cfg, card, here);
                return true;
        }
        return false;
    }

    private static void EditAnswer(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Answer", Answers.Keys, Answers.Names, v => card.Option = v, card.Option);
        if (Answers.TakesNames(card.Option))
        {
            Who(cfg, card, here.Happened.Where(m => m.Kind == Moments.Invited && m.What == "party").Select(m => m.Who));
            if (card.Option == Answers.Join && string.IsNullOrWhiteSpace(card.Extra))
                Ui.Wrapped(Amber, "No names set: this says yes to anyone who invites you.");
            ImGui.TextDisabled("Pair it with When, Invited or Asked, Party. The game may still ask you to confirm.");
        }
        else if (card.Option is Answers.Ready or Answers.NotReady)
        {
            ImGui.TextDisabled("Pair it with When, Invited or Asked, Ready Check.");
            Ui.Wrapped(Amber, "Your party takes this as you being at the keyboard. Prompt mode asks you first.");
        }
        else
        {
            ImGui.TextDisabled("The game keeps this until you change it, and does not say which way it is set now. Add the opposite card to After to undo it.");
        }
        ImGui.TextDisabled("Sends the game's own text command. It does not enter duties, trade, or spend anything.");
    }
}
