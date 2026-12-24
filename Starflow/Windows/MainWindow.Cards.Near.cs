using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for the players, places, and things around you, your minion, and the Player Action card.
public sealed partial class MainWindow
{
    private static readonly string[] CrowdWords = ["empty", "quiet", "busy", "packed"];
    private static readonly string[] CrowdNames = ["Empty", "Quiet (1 to 8)", "Busy (9 to 24)", "Packed (25 or More)"];
    private static readonly string[] MinionKeys = ["random", "summon", "dismiss"];
    private static readonly string[] MinionNames = ["Summon One at Random", "Summon This One", "Send It Away"];

    private bool EditNearCard(Configuration cfg, FlowItem flow, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Nearby: EditCrowd(cfg, flow, card, here); return true;
            case CardType.NearPlayer: EditNearPlayer(cfg, flow, card, here); return true;
            case CardType.Spot: EditSpot(cfg, card, here); return true;
            case CardType.Area:
                MatchText(cfg, "Area", v => card.Value = v, card.Value, "Summerford Farms | /regex/");
                if (here.Area.Length > 0) Fill(cfg, card, here.Area, "area " + here.Area);
                if (here.SubArea.Length > 0) Fill(cfg, card, here.SubArea, "smaller area " + here.SubArea);
                ImGui.TextDisabled("The names the game shows as you walk around a zone.");
                return true;
            case CardType.NearThing: EditNearThing(cfg, card, here); return true;
            case CardType.FishingHole:
                MatchText(cfg, "Name", v => card.Value = v, card.Value, "blank for any, or a fishing hole's name");
                Pick(cfg, "In This Zone", here.FishingHoles.Select(h => h.Name).Distinct().OrderBy(n => n).ToList(), v => card.Value = v);
                Yalms(cfg, card, "Extra Yalms", 0, 0, Spots.RangeMax);
                ImGui.TextWrapped("The game keeps each hole as a circle, so this is close to the shoreline but not exact.");
                return true;
            case CardType.MinionOut:
                MatchText(cfg, "Minion", v => card.Value = v, card.Value, "any, none, a name, or /regex/");
                if (here.Minion.Length > 0) Fill(cfg, card, here.Minion);
                Pick(cfg, "Your Minions", Minions.OwnedNames(), v => card.Value = v);
                return true;
            case CardType.Minion: EditMinion(cfg, card); return true;
            case CardType.PlayerAction: EditPlayerAction(cfg, flow, card, here); return true;
        }
        return false;
    }

    private void EditCrowd(Configuration cfg, FlowItem flow, Card card, World here)
    {
        ImGui.TextDisabled("How Many");
        for (var i = 0; i < CrowdWords.Length; i++)
        {
            if (i > 0) Ui.Next(Ui.ButtonWidth(CrowdNames[i]));
            if (ImGui.SmallButton(CrowdNames[i])) { card.Value = CrowdWords[i]; cfg.Save(); }
        }
        Text(cfg, "Compare", v => card.Value = v, card.Value, ">=10, 5-12, empty, quiet, busy, packed");
        var center = People.Pick(card.Option, People.CenterKeys);
        Choice(cfg, "Where", People.CenterKeys, People.CenterNames, v => card.Option = Swap(card.Option, People.CenterKeys, v), center);
        if (center == "name")
        {
            MatchText(cfg, "Player", v => card.Extra = v, card.Extra, "First Last | Other Name");
            Pick(cfg, "Around Now", here.People.OrderBy(p => p.Far).Select(p => p.Name).Distinct().ToList(), v => card.Extra = v);
        }
        Yalms(cfg, card, "Within (Yalms)", center == "tight" ? People.TightUsual : People.RangeUsual, 1, People.RangeMax);
        for (var i = 0; i < People.SkipKeys.Length; i++)
        {
            if (i > 0) Ui.Next(Ui.CheckWidth(People.SkipNames[i]));
            var skip = People.Skips(card.Option, People.SkipKeys[i]);
            if (!ImGui.Checkbox(People.SkipNames[i], ref skip)) continue;
            card.Option = Swap(card.Option, [People.SkipKeys[i]], skip ? People.SkipKeys[i] : null);
            cfg.Save();
        }
        ImGui.TextWrapped("You are not counted. The game loads a limited number of players at a time, so a very large crowd counts low.");
        CrowdHints(cfg, flow);
    }

    private void EditNearPlayer(Configuration cfg, FlowItem flow, Card card, World here)
    {
        Choice(cfg, "Doing", People.DoingKeys, People.DoingNames, v => card.Option = Swap(card.Option, People.DoingKeys, v), People.Pick(card.Option, People.DoingKeys));
        Choice(cfg, "Who", People.WhoKeys, People.WhoNames, v => card.Option = Swap(card.Option, People.WhoKeys, v), People.Pick(card.Option, People.WhoKeys));
        MatchText(cfg, "Names", v => card.Extra = v, card.Extra, "blank for anyone, First Last | Other Name");
        Pick(cfg, "Around Now", here.People.OrderBy(p => p.Far).Select(p => p.Name).Distinct().ToList(), v => card.Extra = AddWord(card.Extra, v));
        if (!string.IsNullOrWhiteSpace(card.Extra))
        {
            var others = card.Permanent;
            if (ImGui.Checkbox("Anyone but These", ref others)) { card.Permanent = others; cfg.Save(); }
        }
        Yalms(cfg, card, "Within (Yalms)", People.RangeUsual, 1, People.RangeMax);
        Text(cfg, "How Many", v => card.Value = v, card.Value, ">=1");
        foreach (var p in People.Near(here, card).Take(4)) ImGui.TextDisabled(People.Line(p));
        if (People.Pick(card.Option, People.DoingKeys) == "music")
            ImGui.TextWrapped("The game has one volume for all bard music. A flow can quiet it while this player is playing, and any other bard goes quiet with them.");
        CrowdHints(cfg, flow);
    }

    // People move, so a flow about them does better with a little patience.
    private static void CrowdHints(Configuration cfg, FlowItem flow)
    {
        if (flow.LingerSec <= 0)
        {
            if (ImGui.SmallButton("Ignore Passersby")) { flow.HoldSec = Math.Max(flow.HoldSec, 3); flow.LingerSec = 5; cfg.Save(); }
            Ui.Tip("Sets Hold to Start to 3 seconds and Hold to Stop to 5, so people running past do not switch the flow on and off.");
        }
        if (flow.Cards.Exists(c => !c.Off && c.Type == CardType.Setting && c.Section == Section.Do && c.Value.StartsWith("DisplayObjectLimitType", StringComparison.OrdinalIgnoreCase)))
            Ui.Wrapped(Amber, "This flow also changes how many characters are drawn, which can change this count and switch the flow off again. A longer Hold to Stop helps.");
    }

    private static void EditSpot(Configuration cfg, Card card, World here)
    {
        Text(cfg, "Name", v => card.Value = v, card.Value, "My Garden");
        var saved = Spots.TryRead(card.Option, out var zone, out _);
        if (!here.LoggedIn) ImGui.BeginDisabled();
        if (ImGui.Button("Use Where I'm Standing")) { Spots.Save(card, here); cfg.Save(); }
        if (!here.LoggedIn) ImGui.EndDisabled();
        if (saved)
        {
            var name = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>().GetRowOrDefault(zone)?.PlaceName.ValueNullable?.Name.ToString() ?? $"zone #{zone}";
            ImGui.TextDisabled($"Saved in {name}{(card.Extra.Length > 0 ? ", " + card.Extra : string.Empty)}.");
        }
        Yalms(cfg, card, "Within (Yalms)", Spots.SpotUsual, 1, Spots.RangeMax);
        if (card.Extra.Length > 0) ImGui.TextWrapped("A housing spot is yours, so Publish leaves it out.");
    }

    private static void EditNearThing(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Kind", Spots.KindKeys, Spots.KindNames, v => card.Option = v, People.Pick(card.Option, Spots.KindKeys));
        MatchText(cfg, "Name", v => card.Value = v, card.Value, "blank for any, Summoning Bell | Market Board");
        var around = new Dictionary<string, Thing>();
        foreach (var thing in here.Things.OrderBy(t => t.Far)) around.TryAdd($"{thing.Name}, {People.Name(Spots.KindKeys, Spots.KindNames, thing.Kind).ToLowerInvariant()}, {thing.Far:0} yalms", thing);
        Pick(cfg, "Around You Now", [.. around.Keys], v => { card.Value = around[v].Name; card.Option = around[v].Kind; });
        Yalms(cfg, card, "Within (Yalms)", Spots.ThingUsual, 1, Spots.RangeMax);
        ImGui.TextWrapped("Only things the game gives a name are listed. For a garden bed or a corner of a room, use My Spot.");
    }

    private static void EditMinion(Configuration cfg, Card card)
    {
        Choice(cfg, "Do", MinionKeys, MinionNames, v => card.Option = v, card.Option);
        if (card.Option == "dismiss") return;
        var one = card.Option == "summon";
        Text(cfg, one ? "Minion" : "Pick From", v => card.Value = v, card.Value, one ? "Wayward Hatchling" : "blank for all of yours, or Name | Other Name");
        Pick(cfg, "Your Minions", Minions.OwnedNames(), v => card.Value = one ? v : AddWord(card.Value, v));
        ImGui.TextWrapped("A minion that is already out stays out. The one you had before comes back when the flow stops.");
    }

    private static void EditPlayerAction(Configuration cfg, FlowItem flow, Card card, World here)
    {
        var key = PlayerActs.Key(card);
        Choice(cfg, "Action", PlayerActs.Keys, PlayerActs.Names, v => { card.Option = v; card.Value = string.Empty; }, key);
        Choice(cfg, "Who", PlayerActs.WhoKeys, PlayerActs.WhoNames, v => card.Extra = v, PlayerActs.Who(card));
        switch (key)
        {
            case "emote":
                Text(cfg, "Emote", v => card.Value = v, card.Value, "Wave");
                Pick(cfg, "All Emotes", EmoteWatch.Names(), v => card.Value = v);
                break;
            case "mark":
                Combo(cfg, "Sign", PlayerActs.Signs, v => card.Value = v, card.Value);
                break;
            case "tell":
                Text(cfg, "Message", v => card.Value = v, card.Value, "Hi! I'm away right now.");
                TokenHint(card.Value, here);
                break;
        }
        ImGui.TextDisabled("Now: " + (PlayerActs.Find(card, here, out var why) is { } who ? who.Name : why));
        ImGui.TextWrapped(PlayerActs.AsksFirst(key)
            ? "Waits in Prompts for your yes each time, with the player's name. It goes away after five minutes."
            : "Runs right away. It waits while you are in combat or PvP.");
        if (flow.CooldownSec > 0) return;
        Ui.Wrapped(Amber, "Someone else can set this off again and again. A cooldown keeps it from repeating.");
        if (ImGui.SmallButton("Use a 30 Second Cooldown")) { flow.CooldownSec = 30; cfg.Save(); }
    }

    private static void Yalms(Configuration cfg, Card card, string label, int usual, int least, int most)
    {
        var value = card.Number <= 0 ? usual : Math.Min(card.Number, most);
        if (!ImGui.SliderInt(label, ref value, least, most)) return;
        card.Number = Math.Clamp(value, least, most);
        cfg.Save();
    }

    // Puts one of a set of words into Option and takes the others of that set out.
    private static string Swap(string? option, string[] keys, string? key)
    {
        var words = (option ?? string.Empty).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !keys.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList();
        if (key is not null) words.Add(key);
        return string.Join('|', words);
    }
}
