using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the cards that read play and chat, and the Lifestream travel card.
public sealed partial class MainWindow
{
    private static readonly string[] StatKeys = ["hp", "mp", "gp", "cp"];
    private static readonly string[] StatNames = ["HP", "MP", "GP", "CP"];
    private static readonly string[] VitalWhoKeys = ["me", "target", "party-any", "party-all"];
    private static readonly string[] VitalWhoNames = ["You", "Your Target", "Any Other Party Member", "Everyone in the Party"];
    private static readonly string[] EffectWhoKeys = ["me", "target", "party", "party-others"];
    private static readonly string[] EffectWhoNames = ["You", "Your Target", "Anyone in the Party", "Another Party Member"];
    private static readonly string[] HurtKeys = ["any", "player", "npc"];
    private static readonly string[] HurtNames = ["Anything", "A Player", "An NPC"];
    private static readonly string[] ChatChannels = ["tell", "say", "yell", "shout", "party", "alliance", "fc", "ls", "cwls", "novice", "emote", "pvpteam", "echo", WatchLog.ChatPlugin];
    private static readonly string[] ChatChannelNames = ["Tell", "Say", "Yell", "Shout", "Party", "Alliance", "Free Company", "Linkshell", "Cross-World LS", "Novice Network", "Emote", "PvP Team", "Echo", "What Plugins Print"];
    private static readonly string[] EmoteWhoKeys = ["on-me", "by-me", "near"];
    private static readonly string[] EmoteWhoNames = ["Someone Uses It on You", "You Use It", "Anyone Nearby Uses It"];
    private static readonly string[] TravelKeys = ["home", "fc", "apartment", "inn", "gc", "auto"];
    private static readonly string[] TravelNames = ["Your House", "Free Company House", "Your Apartment", "An Inn Room", "Grand Company", "Lifestream's Choice"];

    private bool EditReaction(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Vitals:
                Choice(cfg, "Stat", StatKeys, StatNames, v => card.Option = v, card.Option);
                Choice(cfg, "Whose", VitalWhoKeys, VitalWhoNames, v => card.Extra = v, card.Extra);
                Number(cfg, (card.Option.Length == 0 ? "hp" : card.Option).ToUpperInvariant(), card, 9_999_999, "<50%", percent: true);
                ImGui.TextDisabled("GP and CP only work for you.");
                return true;
            case CardType.Effect:
                Choice(cfg, "On", EffectWhoKeys, EffectWhoNames, v => card.Extra = v, card.Extra);
                var ending = card.Number > 0;
                if (ImGui.Checkbox("Only When It Is Running Out", ref ending)) { card.Number = ending ? 300 : 0; cfg.Save(); }
                Tip("Such as Well Fed with five minutes left. Effects that stay until you lose them don't count.");
                if (card.Number > 0) Seconds(cfg, "Time Left", card.Number, 1, 3600, v => card.Number = (int)v, tip: "This much or less.");
                var seen = here.Me.Effects.Concat(here.TargetUnit.Effects).Concat(here.Party.SelectMany(p => p.Effects))
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                EditList(cfg, card, new ListSpec("Effects", GameData.Effects(), "Search: weakness, well fed...")
                    { CanAll = true, Here = Named([.. seen]), HereLabel = "On Someone Now", Typed = "Weakness | Brink of Death | /regex/" });
                return true;
            case CardType.Enmity:
                Number(cfg, "Enemies", card, 99);
                ImGui.TextDisabled("Counts enemies targeting you, and hostile players in PvP.");
                return true;
            case CardType.Hurt:
                Choice(cfg, "From", HurtKeys, HurtNames, v => card.Option = v, card.Option);
                Seconds(cfg, "In the Last", card.Number <= 0 ? 3 : card.Number, 1, 60, v => card.Number = (int)v);
                EditHit(cfg, card);
                ImGui.TextDisabled("Outside PvP, hits usually count as from an NPC.");
                return true;
            case CardType.PartyDown:
                Number(cfg, "Down", card, 8);
                ImGui.TextDisabled("Party members at 0 HP, you included.");
                return true;
            case CardType.Chat:
                EditChat(cfg, card, here);
                return true;
            case CardType.Lifestream:
                EditTravel(cfg, card, here);
                return true;
            case CardType.Emote:
                EditEmote(cfg, card, here);
                return true;
            case CardType.Ability:
                EditAbility(cfg, card, here);
                return true;
            case CardType.Speak:
                EditSpeak(cfg, card, here);
                return true;
        }
        return false;
    }

    private void EditChat(Configuration cfg, Card card, World here)
    {
        Ui.Wrapped(Amber, "Other people can set this off by typing. Anyone in these channels can make your Do and After cards run, such as emotes, speech, or travel. Pick only the channels and people you trust, or use Prompt mode.");
        ImGui.TextDisabled("Channels");
        var picked = Words(card.Option);
        var changed = false;
        for (var i = 0; i < ChatChannels.Length; i++)
        {
            if (i > 0) Ui.Next(Ui.CheckWidth(ChatChannelNames[i]));
            var on = picked.Contains(ChatChannels[i]);
            if (!ImGui.Checkbox(ChatChannelNames[i] + "##chan", ref on)) continue;
            if (on) picked.Add(ChatChannels[i]); else picked.Remove(ChatChannels[i]);
            changed = true;
        }
        if (changed) { card.Option = string.Join('|', ChatChannels.Where(picked.Contains)); cfg.Save(); }

        Who(cfg, card, here, here.Chat.Where(c => !c.Mine).Select(c => c.Sender));
        if (string.IsNullOrWhiteSpace(card.Extra) && !picked.SetEquals(["echo"]))
            Ui.Wrapped(Red, "No sender set: anyone in those channels can trigger it.");
        MatchText(cfg, "Says", v => card.Value = v, card.Value, "blank for any message, a word, or /regex/");
        HasLink(cfg, card);
        StaysTrue(cfg, card, 5);
        var mine = card.Permanent;
        if (ImGui.Checkbox("Count My Own Messages", ref mine)) { card.Permanent = mine; cfg.Save(); }
        ImGui.TextDisabled("{chatsender}, {chatmessage}, and {chatchannel} are the latest message from someone else.");
    }

    private void EditEmote(Configuration cfg, Card card, World here)
    {
        if (!EmoteWatch.Available)
            Ui.Wrapped(Amber, "Emotes can't be read right now, usually after a game patch. A Chat card on the Emote channel still works.");
        Choice(cfg, "When", EmoteWhoKeys, EmoteWhoNames, v => card.Option = v, card.Option);
        EditList(cfg, card, new ListSpec("Emotes", GameData.EmoteRows(), "Search: wave, bow, dance...")
        {
            Recent = Named([.. here.Emotes.OrderBy(e => e.AgeSec).Select(e => e.Name)]),
            Typed = "Dance | hug | /wave",
            Blank = "Nothing picked, so any emote counts.",
        });
        if (card.Option != "by-me")
        {
            Who(cfg, card, here, here.Emotes.Where(e => !e.ByMe).Select(e => e.Who));
            if (string.IsNullOrWhiteSpace(card.Extra))
                Ui.Wrapped(Amber, "Anyone nearby can set this off with an emote. Use Prompt mode if Do or After does more than notify you.");
        }
        StaysTrue(cfg, card, 5);
        ImGui.TextDisabled("{emoter} and {emote} are the last emote used on you.");
    }

    private void EditAbility(Configuration cfg, Card card, World here)
    {
        if (!AbilityWatch.Available)
            Ui.Wrapped(Amber, "Abilities can't be read right now, usually after a game patch.");
        Choice(cfg, "When", Abilities.Keys, Abilities.Names, v => card.Option = v, card.Option);
        EditList(cfg, card, new ListSpec("Abilities", GameData.AbilityRows(), "Search: raise, sprint, peloton...")
        {
            Exact = true,
            Recent = Named([.. here.Abilities.OrderBy(a => a.AgeSec).Select(a => a.Name)]),
            Typed = "Raise | part of a name | /regex/",
            Blank = "Nothing picked, so any ability counts.",
        });
        if (card.Option is Abilities.OnMe or Abilities.Near)
        {
            Who(cfg, card, here, here.Abilities.Where(a => !a.ByMe && !a.Enemy).Select(a => a.Who));
            if (string.IsNullOrWhiteSpace(card.Extra))
                Ui.Wrapped(Amber, "Any player can set this off. Use Prompt mode if Do or After does more than notify you.");
        }
        StaysTrue(cfg, card, 5);
        ImGui.TextWrapped("Counts when it takes effect, not when the cast starts. Auto-attacks don't count, and in PvP only your own do.");
        ImGui.TextDisabled("In Do cards, {event1} is the ability, and {who} is the other player.");
    }

    private void EditOpenLink(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Link", Links.Keys, Links.Names, v => card.Option = v, card.Option);
        if (card.Option == Links.Mine) Text(cfg, "Address", v => card.Value = v, card.Value, "https://example.com");
        else
        {
            Text(cfg, "Only These Sites", v => card.Extra = v, card.Extra, "youtube.com | spotify.com, or blank for any");
            ImGui.TextDisabled("Pair it with a Tell or Chat card, and press Has a Link there.");
        }
        ImGui.TextWrapped("Shows the whole address and who sent it. Your browser opens only when you press Open in Browser.");
    }

    // For a Tell or Chat card: only messages with a link.
    private static void HasLink(Configuration cfg, Card card)
    {
        if (card.Value == Links.InText || !ImGui.SmallButton("Has a Link")) return;
        card.Value = Links.InText;
        cfg.Save();
    }

    private void EditSpeak(Configuration cfg, Card card, World here)
    {
        EditText(cfg, card, "Say", "Tell from {chatsender}");
        TokenHint(Said(card), here);
        if (Bridges.HasEdge || card.Option == Voices.Edge) Choice(cfg, "Voice", Voices.Keys, Voices.Names, v => card.Option = v, card.Option);
        var edge = card.Option == Voices.Edge;
        var volume = card.Number <= 0 ? 100 : Math.Clamp(card.Number, 1, 100);
        if (!edge || !Bridges.HasEdge)
        {
            if (ImGui.SliderInt("Volume", ref volume, 1, 100)) { card.Number = volume; cfg.Save(); }
            ImGui.SameLine();
        }
        if (ImGui.SmallButton("Test##speak"))
        {
            var text = Tokens.Fill(Test(card).Value, here);
            if (!(edge && Bridges.SayWithEdge(text)) && !Speech.Say(text, volume, out var error)) Plugin.Notify(error);
        }
        if (edge)
        {
            Ui.Wrapped(Ui.Amber, "EdgeTTS sends the text to Microsoft to make the voice. That includes names and tells, if the text has them.");
            ImGui.TextDisabled(Bridges.HasEdge ? "Pick the voice and volume in EdgeTTS." : "EdgeTTS isn't on, so the Windows voice is used.");
        }
        ImGui.TextDisabled("Only you hear it. Without Windows speech, a chat sound plays instead.");
    }

    private void EditTravel(Configuration cfg, Card card, World here)
    {
        var at = Array.IndexOf(TravelKeys, (card.Value ?? string.Empty).Trim().ToLowerInvariant());
        for (var i = 0; i < TravelKeys.Length; i++)
        {
            if (i > 0) Ui.Next(Ui.ButtonWidth(TravelNames[i]));
            var chosen = i == at;
            if (chosen) ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
            if (ImGui.SmallButton(TravelNames[i] + "##travel")) { card.Value = TravelKeys[i]; cfg.Save(); }
            if (chosen) ImGui.PopStyleColor();
        }
        Text(cfg, "Destination", v => card.Value = v, card.Value ?? string.Empty, "home, fc, a world, an aethernet shard, {home}");
        if (here.HomeWorldName.Length > 0 && Ui.Current(here.HomeWorldName, "home world " + here.HomeWorldName, "lshome")) { card.Value = here.HomeWorldName; cfg.Save(); }
        ImGui.TextDisabled("Lifestream picks the route, and refuses while you are busy.");
        TokenHint(card.Value ?? string.Empty, here);
    }

    private static string Short(string text) => text.Length <= 60 ? text : text[..57] + "...";

    // A combo of display names that stores a short key.
    private static void Choice(Configuration cfg, string label, string[] keys, string[] names, Action<string> set, string current)
    {
        var index = Math.Max(0, Array.FindIndex(keys, k => k.Equals(current, StringComparison.OrdinalIgnoreCase)));
        if (!Ui.Combo(label, ref index, names, names.Length)) return;
        set(keys[index]);
        cfg.Save();
    }
}
