using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the Just Happened cards: tells, invites, friends, party changes, arrivals, commendations, duties.
public sealed partial class MainWindow
{
    private bool EditHappenedCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Tell:
                Who(cfg, card, here.Chat.Where(l => l.Channel == "tell" && !l.Mine).Select(l => l.Sender));
                MatchText(cfg, "Says", v => card.Value = v, card.Value, "blank for any message, a word, or /regex/");
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Tokens {tellsender} and {tellmessage} hold the latest one.");
                Ui.Wrapped(Amber, BusyNote);
                if (string.IsNullOrWhiteSpace(card.Extra)) Ui.Wrapped(Amber, "Anyone who sends you a tell sets this off. Keep Do and After harmless, or use Prompt mode.");
                return true;
            case CardType.MissedTells:
                Text(cfg, "How Many", v => card.Value = v, card.Value, ">=1  >=3");
                ImGui.TextWrapped("Counts tells that come while your status is Away, or while the game is behind another window. It starts over when you go away again, and clears when you send a tell or close the Missed Tells box.");
                ImGui.TextDisabled("Tokens {missed} and {missedfrom} say how many and from whom.");
                Ui.Wrapped(Amber, BusyNote);
                return true;
            case CardType.Invited:
                Choice(cfg, "To", HappenedCards.InviteKeys, HappenedCards.InviteNames, v => card.Option = v, card.Option);
                Who(cfg, card, here.Happened.Where(m => m.Kind == Moments.Invited).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("Tokens {inviter} and {invite} say who, and to what. To accept or decline, add an Answer card to Do.");
                return true;
            case CardType.Friend:
                Choice(cfg, "When", HappenedCards.FriendKeys, HappenedCards.FriendNames, v => card.Option = v, card.Option);
                Who(cfg, card, here.Happened.Where(m => m.Kind == Moments.Friend).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                ImGui.TextWrapped("Free Company members show as they log in or out, if the game's own notice for that is on. Friends show when the game refreshes your friend list, such as when you open it. Starflow does not refresh it for you.");
                ImGui.TextDisabled("Token {friend} holds who it was.");
                return true;
            case CardType.PartyChange:
                Choice(cfg, "When", HappenedCards.PartyKeys, HappenedCards.PartyNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Token {partner} holds who joined or left. For as long as you lead the party, use State, Party Leader.");
                return true;
            case CardType.Arrived:
                Choice(cfg, "When", HappenedCards.ArrivedKeys, HappenedCards.ArrivedNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Waits for the loading screen to end. Add a Zone or World card to pick which one.");
                return true;
            case CardType.Commended:
                Text(cfg, "How Many", v => card.Value = v, card.Value, ">=1  >=3  =7");
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("Tokens {commends} and {allcommends} hold how many just now and in all.");
                return true;
            case CardType.DutyMoment:
                Choice(cfg, "When", HappenedCards.DutyKeys, HappenedCards.DutyNames, v => card.Option = v, card.Option);
                MatchText(cfg, "Duty", v => card.Value = v, card.Value, "blank for any, part of a name, or /regex/");
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("Token {dutypop} holds the duty's name.");
                return true;
        }
        return false;
    }

    private const string BusyNote = "While you are set to Busy, the game turns tells away before they reach you and tells the sender you are busy, so Starflow has nothing to see. Away and the other statuses let them through.";

    private static void Who(Configuration cfg, Card card, System.Collections.Generic.IEnumerable<string> seen)
    {
        MatchText(cfg, "From", v => card.Extra = v, card.Extra, "blank for anyone, Name | Other Name, /regex/");
        Pick(cfg, "Recent", seen.Where(n => n.Length > 0).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Extra = AddWord(card.Extra, v));
    }

    private static void StaysTrue(Configuration cfg, Card card, int usual = 5) =>
        Int(cfg, "Stays True (s)", card.Number <= 0 ? usual : card.Number, v => card.Number = Math.Clamp(v, 1, 120));
}
