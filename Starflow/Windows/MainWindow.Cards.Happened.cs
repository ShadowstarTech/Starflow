using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the When Something Happens cards: tells, invites, friends, party changes, arrivals, commendations, duties.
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
                ImGui.TextDisabled("{tellsender} and {tellmessage} are the latest one.");
                Ui.Wrapped(Amber, BusyNote);
                if (string.IsNullOrWhiteSpace(card.Extra)) Ui.Wrapped(Amber, "Anyone who sends you a tell can set this off. Use Prompt mode if Do or After does more than notify you.");
                return true;
            case CardType.MissedTells:
                Text(cfg, "How Many", v => card.Value = v, card.Value, ">=1  >=3");
                ImGui.TextWrapped("Counts tells that come while you are Away or in another window. Sending a tell clears it.");
                ImGui.TextDisabled("{missed} is how many, and {missedfrom} is from whom.");
                Ui.Wrapped(Amber, BusyNote);
                return true;
            case CardType.Invited:
                Choice(cfg, "To", HappenedCards.InviteKeys, HappenedCards.InviteNames, v => card.Option = v, card.Option);
                Who(cfg, card, here.Happened.Where(m => m.Kind == Moments.Invited).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("{inviter} is who, and {invite} is to what. To accept or decline, add an Answer card to Do.");
                return true;
            case CardType.Friend:
                Choice(cfg, "When", HappenedCards.FriendKeys, HappenedCards.FriendNames, v => card.Option = v, card.Option);
                Who(cfg, card, here.Happened.Where(m => m.Kind == Moments.Friend).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                ImGui.TextWrapped("FC members show right away if the game's login notice is on. Friends show when your friend list refreshes, such as when you open it.");
                ImGui.TextDisabled("Token {friend} holds who it was.");
                return true;
            case CardType.PartyChange:
                Choice(cfg, "When", HappenedCards.PartyKeys, HappenedCards.PartyNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("{partner} is who joined or left. To check that you are the leader, use State, Party Leader.");
                return true;
            case CardType.HealthChange:
                Choice(cfg, "Who", HealthWatch.WhoKeys, HealthWatch.WhoNames, v => card.Option = Swap(card.Option, HealthWatch.WhoKeys, v), People.Pick(card.Option, HealthWatch.WhoKeys));
                Choice(cfg, "Does", HealthWatch.WhatKeys, HealthWatch.WhatNames, v => card.Option = Swap(card.Option, HealthWatch.WhatKeys, v), People.Pick(card.Option, HealthWatch.WhatKeys));
                if (People.Pick(card.Option, HealthWatch.WhatKeys) == "hit")
                {
                    var least = HealthWatch.Least(card);
                    if (ImGui.SliderInt("At Least", ref least, HealthWatch.LeastHit, 100, "%d%% of their HP")) { card.Value = $"{least}%"; cfg.Save(); }
                }
                MatchText(cfg, "Names", v => card.Extra = v, card.Extra, "blank for anyone, First Last | Other Name");
                Pick(cfg, "Around Now", here.Party.Select(u => u.Name).Concat(here.People.OrderBy(p => p.Far).Select(p => p.Name)).Distinct().ToList(), v => card.Extra = AddWord(card.Extra, v));
                StaysTrue(cfg, card);
                ImGui.TextDisabled("{who} is their name. A shorter time lets the next one set it off again sooner.");
                return true;
            case CardType.Arrived:
                Choice(cfg, "When", HappenedCards.ArrivedKeys, HappenedCards.ArrivedNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Add a Zone or World card to pick which one.");
                return true;
            case CardType.Commended:
                Text(cfg, "How Many", v => card.Value = v, card.Value, ">=1  >=3  =7");
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("{commends} is how many just now, and {allcommends} is in all.");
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

}
