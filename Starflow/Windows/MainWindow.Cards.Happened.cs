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
                Who(cfg, card, here, here.Chat.Where(l => l.Channel == "tell" && !l.Mine).Select(l => l.Sender));
                MatchText(cfg, "Says", v => card.Value = v, card.Value, "blank for any message, a word, or /regex/");
                HasLink(cfg, card);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("{tellsender} and {tellmessage} are the latest one.");
                Ui.Wrapped(Amber, BusyNote);
                if (string.IsNullOrWhiteSpace(card.Extra)) Ui.Wrapped(Amber, "Anyone who sends you a tell can set this off. Use Prompt mode if Do or After does more than notify you.");
                return true;
            case CardType.MissedTells:
                Number(cfg, "Tells", card, 999);
                ImGui.TextWrapped("Counts tells that come while you are Away or in another window. Sending a tell clears it.");
                ImGui.TextDisabled("{missed} is how many, and {missedfrom} is from whom.");
                Ui.Wrapped(Amber, BusyNote);
                return true;
            case CardType.Invited:
                Choice(cfg, "To", HappenedCards.InviteKeys, HappenedCards.InviteNames, v => card.Option = v, card.Option);
                Who(cfg, card, here, here.Happened.Where(m => m.Kind == Moments.Invited).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("{inviter} is who, and {invite} is to what. To accept or decline, add an Answer card to Do.");
                return true;
            case CardType.Friend:
                Choice(cfg, "When", HappenedCards.FriendKeys, HappenedCards.FriendNames, v => card.Option = v, card.Option);
                EditPeople(cfg, card, here, "Named", "Nobody picked, so any friend counts.", here.Happened.Where(m => m.Kind == Moments.Friend).Select(m => m.Who),
                    whole: true, more: Group("Friends", GameWatch.FriendNames));
                StaysTrue(cfg, card, 10);
                ImGui.TextWrapped("FC members show right away if the game's login notice is on. Friends show when your friend list refreshes, such as when you open it.");
                ImGui.TextDisabled("Token {friend} holds who it was.");
                return true;
            case CardType.PairAsk:
                Choice(cfg, "In", SyncAsks.PluginKeys, SyncAsks.PluginNames, v => card.Option = v, card.Option);
                Who(cfg, card, here, here.Happened.Where(m => m.Kind == Moments.Sync).Select(m => m.Who));
                StaysTrue(cfg, card, 10);
                AllowSync(cfg);
                ImGui.TextDisabled("{who} is who asked. To accept, add an Answer a Pair Request card to Do.");
                return true;
            case CardType.LookChange:
                Choice(cfg, "When", HappenedCards.LookKeys, HappenedCards.LookNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Works through Glamourer. Changing one piece by hand doesn't count.");
                return true;
            case CardType.GotItem:
                EditList(cfg, card, new ListSpec("Items", GameData.CarriedItems(), "Search your bags, or any item")
                {
                    Exact = true, More = GameData.Items, Name = Eval.ItemLabel, Typed = "Tuna | part of a name | /regex/", Blank = "Nothing picked, so any item counts.",
                    Recent = here.Happened.Where(m => m.Kind == Moments.Item).OrderBy(m => m.AgeSec).Select(m => new ListItem(m.What, m.Who, string.Empty)).DistinctBy(i => i.Key).ToList(),
                });
                StaysTrue(cfg, card);
                ImGui.TextWrapped("Looting, gathering, crafting, buying, and rewards all count. So do gil and tomestones. Moving things around doesn't.");
                ImGui.TextDisabled("In Do cards, {event1} is the item, and {event2} is how many.");
                return true;
            case CardType.LevelUp:
                Number(cfg, "Level", card, 100, ">=1");
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("In Do cards, {event1} is the job, and {event2} is the level.");
                return true;
            case CardType.OnScreen:
                Choice(cfg, "Kind", HappenedCards.ScreenKeys, HappenedCards.ScreenNames, v => card.Option = v, card.Option);
                MatchText(cfg, "Says", v => card.Value = v, card.Value, "blank for any, a word, or /regex/");
                if (here.Last(Moments.Screen) is { } shown && Ui.Current(shown.Who, id: "screen")) { card.Value = shown.Who; cfg.Save(); }
                StaysTrue(cfg, card);
                ImGui.TextDisabled("In Do cards, {event} is the message.");
                return true;
            case CardType.MoodleMoment:
                Choice(cfg, "When", MoodleChanges.Keys, MoodleChanges.Names, v => card.Option = v, card.Option);
                EditList(cfg, card, new ListSpec("Moodles", Bridges.AllMoodles().DistinctBy(m => m.Title).Select(m => new ListItem(m.Title, m.Title, m.Folder)).ToList(), "Search your Moodles")
                {
                    Exact = true, Typed = "part of a title | /regex/", Blank = "Nothing picked, so any Moodle counts.", Empty = "Nothing to pick. Is Moodles on?",
                });
                StaysTrue(cfg, card);
                MoodlesNote();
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
                EditPeople(cfg, card, here, "Named", "Nobody picked, so anyone counts.", here.Health.Select(l => l.Who), whole: true);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("{who} is their name. A shorter time lets the next one set it off again sooner.");
                return true;
            case CardType.Arrived:
                Choice(cfg, "When", HappenedCards.ArrivedKeys, HappenedCards.ArrivedNames, v => card.Option = v, card.Option);
                StaysTrue(cfg, card);
                ImGui.TextDisabled("Add a Zone or World card to pick which one.");
                return true;
            case CardType.Commended:
                Number(cfg, "Commendations", card, 23);
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("{commends} is how many just now, and {allcommends} is in all.");
                return true;
            case CardType.DutyMoment:
                Choice(cfg, "When", HappenedCards.DutyKeys, HappenedCards.DutyNames, v => card.Option = v, card.Option);
                EditList(cfg, card, DutySpec(GameData.Duties(), here) with { Blank = "Nothing picked, so any duty counts." });
                StaysTrue(cfg, card, 10);
                ImGui.TextDisabled("Token {dutypop} holds the duty's name.");
                return true;
        }
        return false;
    }

    private const string BusyNote = "While you are set to Busy, the game turns tells away before they reach you and tells the sender you are busy, so Starflow has nothing to see. Away and the other statuses let them through.";

    // Who a tell, invite, or chat message has to be from.
    private void Who(Configuration cfg, Card card, World here, System.Collections.Generic.IEnumerable<string> seen) =>
        EditPeople(cfg, card, here, "From", "Nobody picked, so anyone counts.", seen, whole: true, more: Group("Friends", GameWatch.FriendNames));
}
