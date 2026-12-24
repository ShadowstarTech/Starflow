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
    private static readonly ListItem[] MinionWords = [new("any", "Any Minion", Alone: true), new("none", "No Minion Out", Alone: true)];
    private static readonly ListItem[] MountWords = [new("any", "Any Mount", Alone: true), new("none", "Not Mounted", Alone: true), new("flying", "Flying", Alone: true)];
    private static readonly string[] OwnedNames = ["Bring Out One at Random", "Bring Out This One", "Put It Away"];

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
                ImGui.TextWrapped("Close to the shoreline, but not exact.");
                return true;
            case CardType.MinionOut:
                EditList(cfg, card, new ListSpec("Minions", [.. MinionWords, .. GameData.Plain(OwnedThing.Minions.OwnedNames())], "Search your minions")
                    { Exact = true, Here = Named(here.Minion), Typed = "any, none, a name, or /regex/", Blank = "Nothing picked, so any minion counts." });
                return true;
            case CardType.Minion:
                EditOwned(cfg, card, OwnedThing.Minions, "Minion", "Wayward Hatchling");
                ImGui.TextWrapped("The minion you had out comes back when the flow stops.");
                return true;
            case CardType.MountUse:
                EditOwned(cfg, card, OwnedThing.Mounts, "Mount", "Company Chocobo");
                ImGui.TextWrapped("When the flow stops, you go back to the mount you were on, or get off if you were on foot. If you changed mounts or got off yourself, it stays that way.");
                ImGui.TextWrapped("Moving stops a mount from coming out, and one you're flying on stays. To stay mounted, tick Keep This One.");
                return true;
            case CardType.AccessoryUse:
                EditOwned(cfg, card, OwnedThing.Accessories, "Accessory", "Parasol");
                ImGui.TextWrapped("The accessory you had out comes back when the flow stops, unless you changed it yourself.");
                return true;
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
        ImGui.TextWrapped("You are not counted. Very large crowds count low, because the game only loads so many players.");
        CrowdHints(cfg, flow);
    }

    private void EditNearPlayer(Configuration cfg, FlowItem flow, Card card, World here)
    {
        var doing = People.Pick(card.Option, People.DoingKeys);
        Choice(cfg, "Doing", People.DoingKeys, People.DoingNames, v => { card.Option = Swap(card.Option, People.DoingKeys, v); card.Detail = string.Empty; }, doing);
        if (doing == "at-name")
        {
            MatchText(cfg, "Their Target", v => card.Detail = v, card.Detail, "First Last | Other Name");
            Pick(cfg, "Players Here", here.People.OrderBy(p => p.Far).Select(p => p.Name).Distinct().ToList(), v => card.Detail = AddWord(card.Detail, v));
        }
        else if (doing is "effect" or "no-effect")
        {
            MatchText(cfg, "Effect", v => card.Detail = v, card.Detail, "Well Fed | Sprint | /regex/");
            Pick(cfg, "Effects Around Now", here.People.SelectMany(p => p.Effects ?? []).Distinct().OrderBy(e => e, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Detail = AddWord(card.Detail, v));
        }
        if (People.Asks(card) is not null) ImGui.TextDisabled("Not read in PvP.");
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
        if (doing == "music")
            ImGui.TextWrapped("The game has one volume for all bards. Turning it down quiets every bard, not only this one.");
        CrowdHints(cfg, flow);
    }

    // People move, so a flow about them does better with a little patience.
    private static void CrowdHints(Configuration cfg, FlowItem flow)
    {
        if (flow.LingerSec <= 0)
        {
            if (ImGui.SmallButton("Ignore Passersby")) { flow.HoldSec = Math.Max(flow.HoldSec, 3); flow.LingerSec = 5; cfg.Save(); }
            Ui.Tip("Sets Hold to Start to 3 sec and Hold to Stop to 5 sec, so people running past are ignored.");
        }
        if (flow.Cards.Exists(c => !c.Off && c.Type == CardType.Setting && c.Section == Section.Do && c.Value.StartsWith("DisplayObjectLimitType", StringComparison.OrdinalIgnoreCase)))
            Ui.Wrapped(Amber, "This flow also changes how many characters are shown, which can change this count. A longer Hold to Stop helps.");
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
        ImGui.TextWrapped("Only named things are listed. For anything else, use My Spot.");
    }

    // Minions, mounts, and fashion accessories.
    private void EditOwned(Configuration cfg, Card card, OwnedThing thing, string label, string example)
    {
        Choice(cfg, "Do", OwnedPick.Keys, OwnedNames, v => card.Option = v, card.Option);
        if (card.Option == OwnedPick.Dismiss) return;
        if (card.Option == OwnedPick.Summon)
        {
            Text(cfg, label, v => card.Value = v, card.Value, example);
            Pick(cfg, "Pick from Yours", thing.OwnedNames(), v => card.Value = v);
            return;
        }
        EditList(cfg, card, new ListSpec("Pick From", GameData.Plain(thing.OwnedNames()), "Search yours") { Blank = "Nothing picked, so any of yours can come out." });
    }

    private void EditPlayerAction(Configuration cfg, FlowItem flow, Card card, World here)
    {
        var key = PlayerActs.Key(card);
        Choice(cfg, "Action", PlayerActs.Keys, PlayerActs.Names, v => { card.Option = v; card.Value = string.Empty; RandomPick.Off(card); }, key);
        Choice(cfg, "Who", PlayerActs.WhoKeys, PlayerActs.WhoNames, v => card.Extra = v, PlayerActs.Who(card));
        switch (key)
        {
            case "emote":
                EditNames(cfg, card, new ListSpec("Emotes", GameData.Plain(EmoteWatch.Names()), "Search: wave, bow, dance..."), () =>
                {
                    Text(cfg, "Emote", v => card.Value = v, card.Value, "Wave");
                    Pick(cfg, "All Emotes", EmoteWatch.Names(), v => card.Value = v);
                });
                break;
            case "mark":
                Combo(cfg, "Sign", PlayerActs.Signs, v => card.Value = v, card.Value);
                break;
            case "tell":
                EditText(cfg, card, "Message", "Hi! I'm away right now.");
                TokenHint(Said(card), here);
                break;
        }
        ImGui.TextDisabled("Now: " + (PlayerActs.Find(card, here, out var why) is { } who ? who.Name : why));
        ImGui.TextWrapped(PlayerActs.AsksFirst(key)
            ? "Waits in Prompts for your yes each time, with the player's name. It goes away after five minutes."
            : "Runs right away. In combat it waits until the fight is over, for up to ten minutes. It is off in PvP.");
        if (flow.CooldownSec > 0) return;
        Ui.Wrapped(Amber, "Other people can set this off over and over. A Cooldown prevents that.");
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
