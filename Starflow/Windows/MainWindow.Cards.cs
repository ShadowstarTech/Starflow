using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;

namespace Starflow.Windows;

public sealed partial class MainWindow
{
    // Sunday first, as most calendars show it. The stored text uses the same short names in any order.
    private static readonly string[] DayNames = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];
    private static readonly string[] PartyBands = ["solo", "light", "full", "alliance", "party", "custom count"];
    private static readonly string[] PartyBandNames = ["Solo (1)", "Light Party (2-4)", "Full Party (5-8)", "Alliance", "Any Party (2+)", "Custom Count"];
    private string optionFilter = string.Empty;
    private string modFilter = string.Empty;
    private string commandFilter = string.Empty;
    private string pickMessage = string.Empty;
    private string probeMessage = string.Empty;

    private void DrawInspector(Configuration cfg)
    {
        if (side == Side.Shared)
        {
            DrawShared(cfg);
            return;
        }
        var flow = cfg.Flows.Find(f => f.Id == selectedId);
        if (side == Side.Scene)
        {
            DrawScene(cfg);
            return;
        }
        if (side == Side.Guide)
        {
            DrawGuide(cfg);
            return;
        }
        if (side == Side.Starter)
        {
            DrawStarter(cfg);
            return;
        }
        if (side == Side.Publish && publishFolder.Length > 0)
        {
            DrawPublish(cfg, null);
            return;
        }
        if (side == Side.Import || flow is null)
        {
            DrawImport(cfg);
            return;
        }
        if (side == Side.Publish)
        {
            DrawPublish(cfg, flow);
            return;
        }

        var card = flow.Cards.Find(c => c.Id == selectedCard);
        if (card is null)
        {
            ImGui.TextDisabled("Select a card to edit it.");
            ImGui.Separator();
            Why(flow);
            return;
        }

        DrawCardDetails(flow, card);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        DrawCardEditor(cfg, flow, card);
    }

    // Top half: what the card is, whether it is doing anything, and why the flow is on or off. Read only.
    private void DrawCardDetails(FlowItem flow, Card card)
    {
        var here = plugin.Engine.Last;
        var index = flow.In(card.Section).IndexOf(card);
        ImGui.TextDisabled($"{Catalog.Key(card.Section, Math.Max(0, index))} · {card.Section} · {Describe(card.Type)}");
        if (card.Off) Ui.Wrapped(Ui.Grey, card.Title + "  (off, skipped)");
        else ImGui.TextWrapped(card.Title);
        if (!string.IsNullOrWhiteSpace(card.Note)) Ui.Wrapped(Ui.Grey, card.Label);

        if (card.Off) ImGui.TextDisabled("Switched off. The flow runs as if this card were not there.");
        else
        {
            var error = plugin.Engine.Error(card.Id);
            if (error is not null) Ui.Wrapped(Red, "Last run: " + error);
            var gap = Catalog.Missing(card);
            if (gap is not null) ImGui.TextColored(Amber, "Needs a " + gap);

            foreach (var name in Catalog.PluginsOf(card)) PluginNote(name);
            if (card.Section == Section.Do && LoggedOut.Waits(flow) && !LoggedOut.Runs(card))
                Ui.Wrapped(Amber, "Skipped while you're logged out. This card needs a character.");

            // What the game says right now, for every condition, so the fields below have something to compare against.
            if (CardType.IsCondition(card.Type) && card.Type != CardType.Or)
            {
                var live = here.Known && Eval.CardMatches(card, here);
                Ui.Dot(live, live ? Green : Ui.Grey);
                ImGui.SameLine();
                ImGui.TextColored(live ? Green : Ui.Grey, live ? "True right now" : "False right now");
            }
        }
        if (CardType.IsCondition(card.Type))
        {
            var now = NowText(card, here);
            if (now.Length > 0) Ui.Wrapped(Teal, "Right now: " + now);
        }

        if (CardType.IsSlotted(card) && card.Section == Section.Do)
            ImGui.TextDisabled(card.Keep || flow.OnStop == StopMode.Keep
                ? "Left as it is when the flow stops."
                : "Put back when the flow stops.");
        if (AlsoChange(plugin.Configuration, flow, card) is { Length: > 0 } others) Ui.Wrapped(Ui.Grey, others);
        if (!CardType.IsSlotted(card) && card.Section == Section.Do && CardTable.Find(card.Type) is { Lasts: true })
            ImGui.TextDisabled("Not put back when the flow stops. Add a card to After to undo it.");
        if (CardType.IsSlotted(card) && card.Section == Section.After)
            ImGui.TextDisabled("Stays this way after the flow stops.");

        ImGui.Spacing();
        if (ImGui.CollapsingHeader("Why This Flow Is, or Is Not, Running", ImGuiTreeNodeFlags.DefaultOpen)) Why(flow, false);
    }

    private (string Card, int Revision, string Text) alsoChange = (string.Empty, -1, string.Empty);

    // Flows that change the same thing. Worked out once for each card and each change, because this is drawn on every frame.
    private string AlsoChange(Configuration cfg, FlowItem flow, Card card)
    {
        if (alsoChange.Card == card.Id && alsoChange.Revision == cfg.Revision) return alsoChange.Text;
        var others = Catalog.AlsoChange(flow, card, cfg.Flows);
        var text = others.Count == 0 ? string.Empty
            : $"Also changed by {string.Join(", ", others.Take(3).Select(f => $"{f.Name} (priority {f.Priority})"))}{(others.Count > 3 ? $", and {others.Count - 3} more" : string.Empty)}. This flow has priority {flow.Priority}. When both are on, the higher one wins.";
        alsoChange = (card.Id, cfg.Revision, text);
        return text;
    }

    // Bottom half: everything you can change on the card.
    private void DrawCardEditor(Configuration cfg, FlowItem flow, Card card)
    {
        ImGui.TextUnformatted("Edit");
        var cardOn = !card.Off;
        if (ImGui.Checkbox("On##card", ref cardOn)) { card.Off = !cardOn; cfg.Save(); }
        Ui.Tip("Untick to skip this card without deleting it.");
        if (CardType.IsCondition(card.Type) && card.Type != CardType.Or)
        {
            ImGui.SameLine();
            var not = card.Not;
            if (ImGui.Checkbox("Not", ref not)) { card.Not = not; cfg.Save(); }
            Tip("Match when this is false.");
        }
        if (card.Section == Section.Do && CardTable.Find(card.Type)?.CanGoBack?.Invoke(card) == true)
        {
            ImGui.SameLine();
            var back = card.Back;
            if (ImGui.Checkbox("Put Back When the Flow Stops", ref back)) { (card.Back, card.Keep) = (back, false); cfg.Save(); }
            Tip("What you had before goes back when the flow stops. Untick it to leave the change in place.");
        }
        else if (CardType.IsSlotted(card) && card.Section == Section.Do)
        {
            ImGui.SameLine();
            var keep = card.Keep;
            if (ImGui.Checkbox("Keep This One", ref keep)) { card.Keep = keep; cfg.Save(); }
            Tip("Leaves this as it is when the flow stops.");
        }
        DrawExamples(cfg, card);
        if (!CardType.IsCondition(card.Type)) EditPick(cfg, flow, card);

        var note = card.Note ?? string.Empty;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint("##note", "Short description, shown on the card", ref note, Card.NoteMax))
        {
            card.Note = note;
            cfg.Save();
        }

        ImGui.PushItemWidth(Ui.Wrap ? -Math.Min(110, ImGui.GetContentRegionAvail().X * 0.4f) : -110);
        // So the "Now:" lines can fill in {who}.
        var here = plugin.Engine.Last;
        here.About = plugin.Engine.AboutOf(flow);
        try { Edit(cfg, flow, card); }
        finally { here.About = string.Empty; }
        ImGui.PopItemWidth();
    }

    // Which random pick the card is in, if any.
    private static void EditPick(Configuration cfg, FlowItem flow, Card card)
    {
        var group = Picks.Group(card);
        string[] names = ["Runs Every Time", .. Picks.Groups.Select(g => $"Random Pick {g}")];
        var at = Array.IndexOf(Picks.Groups, group) + 1;
        ImGui.SetNextItemWidth(170);
        if (Ui.Combo("##pick", ref at, names, names.Length)) { card.Pick = at == 0 ? string.Empty : Picks.Groups[at - 1]; cfg.Save(); }
        Tip("Cards with the same letter share a pick. One of them runs each time.");
        if (group.Length == 0) return;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(90);
        var weight = Picks.Weight(card);
        if (ImGui.SliderInt("Chance", ref weight, 1, Picks.WeightMax)) { card.Weight = Math.Clamp(weight, 1, Picks.WeightMax); cfg.Save(); }
        Tip("How often this card is picked. 2 comes up twice as often as 1.");
        ImGui.SameLine();
        ImGui.TextDisabled(Picks.Odds(flow.In(card.Section), card));
    }

    private static string Describe(string type) => CardTable.Find(type)?.Label ?? type;

    private void Why(FlowItem flow, bool title = true)
    {
        if (title) ImGui.TextColored(Teal, "Why This Flow Is, or Is Not, Running");
        foreach (var line in plugin.Engine.Why(flow))
        {
            if (line.StartsWith("Why:", StringComparison.Ordinal)) ImGui.TextWrapped(line[4..].Trim());
            else if (line.StartsWith("yes", StringComparison.Ordinal)) Ui.Wrapped(Green, line);
            else if (line.StartsWith("no", StringComparison.Ordinal)) Ui.Wrapped(Ui.Grey, line);
            else ImGui.TextDisabled(line);
        }
    }

    // Duties by name, for the cards that ask which one.
    private static ListSpec DutySpec(IReadOnlyList<ListItem> rows, World here) => new("Duties", rows, "Search: aurum vale, extreme, savage...")
    {
        Exact = true,
        Here = !here.Has("InDuty") ? [] : here.DutyId > 0 && GameData.Duties().FirstOrDefault(d => d.Label.Equals(here.DutyName, StringComparison.OrdinalIgnoreCase)) is { } duty ? [duty] : Named(here.TerritoryName),
        Typed = "Aurum Vale | part of a name | /regex/",
        Name = Eval.DutyLabel,
    };

    private static string NowText(Card card, World w) =>
        !w.LoggedIn ? w.Line() : CardTable.Find(card.Type)?.Now is { } now ? now(w, card) : NowPlugin(card);

    private void Edit(Configuration cfg, FlowItem flow, Card card)
    {
        var here = plugin.Engine.Last;
        switch (card.Type)
        {
            case CardType.State: EditState(cfg, card, here); break;
            case CardType.GameWindow: EditGameWindow(cfg, card, here); break;
            case CardType.Place:
                EditList(cfg, card, new ListSpec("Place", GameData.PlaceRows, "Search: town, inn, dungeon...") { Now = i => here.Places.Contains(i.Key) || here.Has(i.Key) });
                break;
            case CardType.Duty:
                EditList(cfg, card, DutySpec(GameData.DutyRows(), here) with { Now = i => Eval.Duty(here, ValueList.Token(i, true)) });
                ImGui.TextDisabled("A duty counts while you are in it.");
                break;
            case CardType.Role:
                EditList(cfg, card, new ListSpec("Roles", Catalog.Roles, string.Empty) { Now = i => Eval.Role(here, i.Key) });
                break;
            case CardType.Target:
                Combo(cfg, "Target", Catalog.Targets, v => card.Value = v, card.Value);
                EditPeople(cfg, card, here, "Named", "Nobody picked, so any name counts.", current: here.TargetName,
                    more: Group("NPCs and Things Around You", here.Things.Where(t => t.Kind != "minion").Select(t => t.Name)));
                break;
            case CardType.Group:
            case CardType.Party:
                EditParty(cfg, card);
                break;
            case CardType.Account:
                Combo(cfg, "World", Catalog.Accounts, v => card.Value = v, card.Value);
                if (here.Account.Length > 0) Fill(cfg, card, here.Account);
                break;
            case CardType.Job:
                EditList(cfg, card, new ListSpec("Jobs", GameData.JobRows(), "Search: WHM, bard...")
                {
                    Here = GameData.JobRows().Where(j => j.Key == here.JobAbbr).ToList(),
                    Now = i => i.Key == here.JobAbbr,
                    Typed = "WHM | SCH, names, or /regex/",
                });
                break;
            case CardType.Zone:
                EditList(cfg, card, new ListSpec("Zones", GameData.Zones(), "Search: limsa, noscea, 129")
                {
                    Exact = true,
                    Here = GameData.Zone(here.TerritoryId) is { } zone ? [zone] : [],
                    Recent = plugin.Visited.Select(GameData.Zone).OfType<ListItem>().DistinctBy(z => z.Key).ToList(),
                    Now = i => i.Label.Equals(here.TerritoryName, StringComparison.OrdinalIgnoreCase),
                    Typed = "Limsa | #129 | /regex/",
                    Name = Eval.ZoneLabel,
                });
                break;
            case CardType.Region:
                EditList(cfg, card, new ListSpec("Regions", GameData.Regions(), "Search: noscea, thanalan...") { Exact = true, Here = Named(here.RegionName), Typed = "La Noscea | /regex/" });
                break;
            case CardType.World:
                EditList(cfg, card, new ListSpec("Worlds", GameData.Worlds(), "Search: a world or data center") { Exact = true, Here = Named(here.WorldName, here.HomeWorldName), Typed = "World name" });
                ImGui.TextDisabled("Your home world or the one you're on.");
                break;
            case CardType.DataCenter:
                EditList(cfg, card, new ListSpec("Data Centers", GameData.DataCenters(), "Search: a data center") { Exact = true, Here = Named(here.DataCenterName), Typed = "Name" });
                break;
            case CardType.Character:
                EditList(cfg, card, new ListSpec("Characters", Named([.. cfg.Characters]), "Search your characters")
                {
                    Whole = true,
                    Own = "First Last@World",
                    Here = Named(here.CharacterKey),
                    Now = i => i.Key.Equals(here.CharacterKey, StringComparison.OrdinalIgnoreCase),
                    Typed = "First Last | First Last@World | /regex/",
                    Empty = "Characters show here once you have logged in with them.",
                    Tall = 170,
                });
                ImGui.TextDisabled("@World is the home world. Leave it off to match the name on any world.");
                ImGui.TextDisabled("For one flow per character, use Duplicate.");
                break;
            case CardType.Weekday:
            {
                var days = DayChecks(card.Value, out var changed);
                if (changed) { card.Value = days.Length == 0 ? "sat,sun" : days; cfg.Save(); }
                break;
            }
            case CardType.Level:
                Number(cfg, "Level", card, 100, ">=100");
                break;
            case CardType.NearbyName:
                EditPeople(cfg, card, here, "Named", "Pick a player, or type a name.", at: ListField.Value, none: "Nobody Yet");
                break;
            case CardType.Time:
                EditClock(cfg, card, here);
                break;
            case CardType.Schedule: EditSchedule(cfg, card); break;
            case CardType.Chance: EditChance(cfg, flow, card); break;
            case CardType.Times or CardType.InOrder: EditSteps(cfg, card); break;
            case CardType.Or: EditOr(flow, card); break;
            case CardType.Every: EditEvery(cfg, card); break;
            case CardType.WaitUntil: EditWaitUntil(cfg, card, here); break;
            case CardType.OnlyIf: EditOnlyIf(cfg, card, here); break;
            case CardType.Otherwise:
                ImGui.TextWrapped("The cards below run when the Only If above wasn't true. Add an Either Way card to end it.");
                break;
            case CardType.EitherWay:
                ImGui.TextWrapped("The cards below run whether the Only If above was true or not.");
                break;
            case CardType.Ask: EditAsk(cfg, card, here); break;
            case CardType.Again: EditAgain(cfg, card); break;
            case CardType.TimerSet: EditTimerSet(cfg, card); break;
            case CardType.Timer: EditTimer(cfg, card); break;
            case CardType.Weather: EditWeather(cfg, card, here); break;
            case CardType.Bags: EditBags(cfg, card); break;
            case CardType.Gear: EditGear(cfg, card); break;
            case CardType.Dailies: EditDailies(cfg, card, here); break;
            case CardType.CopyText:
                EditText(cfg, card, "Text", "{who} in {zone}");
                TokenHint(Said(card), here);
                ImGui.TextDisabled("Replaces what is on your clipboard. Paste it anywhere with Ctrl+V.");
                break;
            case CardType.OpenLink: EditOpenLink(cfg, card, here); break;
            case CardType.Journal: EditJournal(cfg, card, here); break;
            case CardType.GameTime: EditGameTime(cfg, card, here); break;
            case CardType.Mount:
                EditList(cfg, card, new ListSpec("Mounts", [.. MountWords, .. GameData.Plain(OwnedThing.Mounts.OwnedNames())], "Search your mounts")
                    { Exact = true, Here = Named(here.Mount), Typed = "any, none, flying, a name, or /regex/", Blank = "Nothing picked, so any mount counts." });
                break;
            case CardType.Status:
                EditList(cfg, card, new ListSpec("Statuses", GameData.StatusRows(), "Search: busy, camera...") { Here = Named(here.OnlineStatus), Typed = "Busy | Away from Keyboard" });
                break;
            case CardType.Housing: EditHousing(cfg, card, here); break;

            case CardType.Command: EditCommand(cfg, flow, card, here); break;
            case CardType.Wait:
                EditWait(cfg, card);
                ImGui.TextDisabled("Only the next card waits. When and Until are still checked.");
                break;
            case CardType.SearchComment:
                EditText(cfg, card, "Comment", "In {zone} on {world}");
                if (cfg.CommentTemplates.Count > 0)
                    Pick(cfg, "Templates", cfg.CommentTemplates, v => { if (Many(card)) PutList(cfg, card, [.. RandomPick.Pool(card), v]); else card.Value = v; });
                if (!Many(card) && !string.IsNullOrWhiteSpace(card.Value) && !cfg.CommentTemplates.Contains(card.Value.Trim()))
                {
                    if (cfg.CommentTemplates.Count > 0) ImGui.SameLine();
                    if (ImGui.SmallButton("Save as Template")) { cfg.CommentTemplates.Add(card.Value.Trim()); cfg.Save(); }
                }
                TokenHint(Said(card), here);
                if (RandomPick.Pool(card).Exists(v => Tokens.Fill(v, here).Length > ChatSender.CommentMax)) ImGui.TextColored(Amber, $"Cut to {ChatSender.CommentMax} characters.");
                Ui.Wrapped(Amber, "Other players see this in /search and on your profile.");
                if (card.Back && card.Section == Section.Do && here.LoggedIn && here.SearchComment.Trim().Length == 0)
                    Ui.Wrapped(Amber, "Your comment is blank, or the game hasn't loaded it yet. Until it has, there is nothing to put back. Opening your Search Info loads it.");
                break;
            case CardType.PartyFinder: EditPartyFinder(cfg, card, here); break;
            case CardType.Online:
                Combo(cfg, "Status", Catalog.StatusTokens, v => card.Value = v, card.Value);
                ImGui.TextDisabled("Put back when the flow stops, except statuses with no command, such as Mentor.");
                break;
            case CardType.Collection:
                Text(cfg, "Collection", v => card.Value = v, card.Value, "Collection name");
                if (Bridges.PluginSets() is { Count: > 0 } mine)
                {
                    Pick(cfg, "Your Collections", [.. mine.Select(c => c.Name)], v => card.Value = v);
                    if (mine.FirstOrDefault(c => c.Name == card.Value.Trim()) is { Name: not null } set) ImGui.TextDisabled(set.On ? "It is on right now." : "It is off right now.");
                    else if (card.Value.Trim().Length > 0) ImGui.TextColored(Amber, "You have no collection with this name. Capitals count.");
                }
                Flag(cfg, card, "Enable", "Enables the collection.", "Disables the collection.");
                break;
            case CardType.Setting: EditSetting(cfg, card); break;
            case CardType.GearSet: EditGearSet(cfg, card); break;
            case CardType.BardMute:
                if (!cfg.MuteBards)
                {
                    Ui.Wrapped(Amber, "This is off until you turn on Allow Muting One Bard in Settings.");
                    if (ImGui.Button("Open Settings")) plugin.ToggleConfig();
                }
                EditPeople(cfg, card, here, "Who", "Nobody picked, so it mutes whoever set off the flow.", current: here.TargetName, none: "Whoever Set Off This Flow");
                ImGui.TextWrapped("Bards who stand on the same spot can't be told apart. You may still hear a tick at the start of a note.");
                ImGui.TextDisabled("Pairs well with When, Nearby Player, Playing Music.");
                break;
            case CardType.HudLayout: EditHudLayout(cfg, card); break;
            case CardType.Glamour:
                EditNames(cfg, card, new ListSpec("Designs", GameData.Plain(Bridges.GlamourNames()), "Search your designs"), () =>
                {
                    Text(cfg, "Design", v => card.Value = v, card.Value, "Design name or id");
                    Pick(cfg, "Designs", Bridges.GlamourNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                });
                ImGui.TextDisabled("Applies to you. Glamourer puts your look back when the flow stops.");
                break;
            case CardType.Title: EditTitle(cfg, card, here); break;
            case CardType.MoodleMade: EditMadeMoodle(cfg, card, here); break;
            case CardType.PlateLine: EditPlateLine(cfg, card, here); break;
            case CardType.PlateMark: EditPlateMark(cfg, card, here); break;
            case CardType.PlatePart: EditPlatePart(cfg, card); break;
            case CardType.GlamourItem: EditGlamourItem(cfg, card); break;
            case CardType.GlamourShow: EditGlamourShow(cfg, card); break;
            case CardType.GlamourRevert:
                ImGui.TextDisabled("Asks Glamourer to revert your appearance.");
                break;
            case CardType.PenumbraMod: EditMod(cfg, card); break;
            case CardType.PenumbraCollection:
                Text(cfg, "Collection", v => card.Value = v, card.Value, "collection name");
                Pick(cfg, "Collections", Bridges.PenumbraCollections().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                ImGui.TextDisabled("Changes your own character's collection.");
                break;
            case CardType.PenumbraReset:
                Text(cfg, "Directory", v => card.Option = v, card.Option, "blank resets every temp change Starflow made");
                Text(cfg, "Name", v => card.Value = v, card.Value, "mod name");
                break;
            case CardType.Logout:
            case CardType.CloseGame:
                Flag(cfg, card, "Prompt First", "Starflow puts it in Prompts and waits for a yes.", "Sends straight away.");
                ImGui.TextDisabled("The game may show its own dialog too.");
                break;
            case CardType.Webhook: EditWebhook(cfg, card, here); break;
            default:
                if (!EditVenueCard(cfg, card, here) && !EditFlowCard(cfg, flow, card) && !EditNearCard(cfg, flow, card, here) && !EditPluginCard(cfg, card, here) && !EditHappenedCard(cfg, card, here) && !EditAlertCard(cfg, card, here) && !EditSavedCard(cfg, card, here)) EditReaction(cfg, card, here);
                break;
        }
    }
}
