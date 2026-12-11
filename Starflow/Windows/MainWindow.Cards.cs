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
    private static readonly string[] PartyBandNames = ["Solo (1)", "Light party (2-4)", "Full party (5-8)", "Alliance", "Any party (2+)", "Custom count"];
    private string optionFilter = string.Empty;
    private string modFilter = string.Empty;
    private string commandFilter = string.Empty;
    private string[]? statusNames;
    private string pickMessage = string.Empty;
    private string probeMessage = string.Empty;

    private void DrawInspector(Configuration cfg)
    {
        if (showShared)
        {
            DrawShared(cfg);
            return;
        }
        var flow = cfg.Flows.Find(f => f.Id == selectedId);
        if (showImport || flow is null)
        {
            DrawImport(cfg);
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

            // What the game says right now, for every condition, so the fields below have something to compare against.
            if (CardType.IsCondition(card.Type))
            {
                var live = here.LoggedIn && Eval.CardMatches(card, here);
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

        if (CardType.IsSlotted(card.Type) && card.Section == Section.Do)
            ImGui.TextDisabled(card.Keep || flow.OnStop == StopMode.Keep
                ? "Left as it is when the flow stops."
                : "Put back when the flow stops, after After runs.");
        if (CardType.IsSlotted(card.Type) && card.Section == Section.After)
            ImGui.TextDisabled("Written on the way out. Revert will not undo it.");

        ImGui.Spacing();
        if (ImGui.CollapsingHeader("Why this flow is, or is not, running", ImGuiTreeNodeFlags.DefaultOpen)) Why(flow, false);
    }

    // Bottom half: everything you can change on the card.
    private void DrawCardEditor(Configuration cfg, FlowItem flow, Card card)
    {
        ImGui.TextUnformatted("Edit");
        var cardOn = !card.Off;
        if (ImGui.Checkbox("On##card", ref cardOn)) { card.Off = !cardOn; cfg.Save(); }
        Ui.Tip("Untick to keep this card in the flow but skip it. Tick to use it again.");
        if (CardType.IsCondition(card.Type))
        {
            ImGui.SameLine();
            var not = card.Not;
            if (ImGui.Checkbox("Not", ref not)) { card.Not = not; cfg.Save(); }
            Tip("Match when this is false.");
        }
        if (CardType.IsSlotted(card.Type) && card.Section == Section.Do)
        {
            ImGui.SameLine();
            var keep = card.Keep;
            if (ImGui.Checkbox("Keep this one", ref keep)) { card.Keep = keep; cfg.Save(); }
            Tip("Leave this value as it is when the flow stops, instead of putting the old one back.");
        }

        var note = card.Note ?? string.Empty;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint("##note", "Short description, shown on the card", ref note, Card.NoteMax))
        {
            card.Note = note;
            cfg.Save();
        }

        ImGui.PushItemWidth(Ui.Wrap ? -Math.Min(110, ImGui.GetContentRegionAvail().X * 0.4f) : -110);
        Edit(cfg, flow, card);
        ImGui.PopItemWidth();
    }

    private static string Describe(string type)
    {
        if (type == CardType.Party) return "Party size";
        return Catalog.For(Section.When).Concat(Catalog.For(Section.Do)).FirstOrDefault(d => d.Type == type)?.Label ?? type;
    }

    private void Why(FlowItem flow, bool title = true)
    {
        if (title) ImGui.TextColored(Teal, "Why this flow is, or is not, running");
        foreach (var line in plugin.Engine.Why(flow))
        {
            if (line.StartsWith("Why:", StringComparison.Ordinal)) ImGui.TextWrapped(line[4..].Trim());
            else if (line.StartsWith("yes", StringComparison.Ordinal)) Ui.Wrapped(Green, line);
            else if (line.StartsWith("no", StringComparison.Ordinal)) Ui.Wrapped(Ui.Grey, line);
            else ImGui.TextDisabled(line);
        }
    }

    private static string NowText(Card card, World w)
    {
        if (!w.LoggedIn) return "not logged in";
        return card.Type switch
        {
            CardType.State => w.States.Count == 0 ? "nothing special" : string.Join(", ", w.States.OrderBy(s => s)),
            CardType.Place => string.Join(", ", w.Places.OrderBy(s => s)) is { Length: > 0 } p ? p : "Overworld",
            CardType.Duty => w.Has("InDuty") ? $"in a duty: {(w.DutyName.Length > 0 ? w.DutyName : w.TerritoryName)}"
                : w.Has("InQueue") || w.Has("DutyReady") ? "in the queue" : "not in a duty",
            CardType.Zone => $"{w.TerritoryName} (#{w.TerritoryId})",
            CardType.Region => w.RegionName,
            CardType.World => w.Account == "visiting" ? $"{w.WorldName} (home {w.HomeWorldName})" : w.WorldName,
            CardType.DataCenter => w.DataCenterName,
            CardType.Character => w.CharacterKey,
            CardType.Account => w.Account == "visiting" ? $"visiting {w.WorldName}, home {w.HomeWorldName}" : $"home, {w.WorldName}",
            CardType.Housing => w.Housing.Line(),
            CardType.Group or CardType.Party => $"{w.PartySize} in party ({w.Group})" + (w.Companions > 0 ? $", plus {w.Companions} companion or pet" : string.Empty),
            CardType.Job => $"{w.JobName} ({w.JobAbbr}), level {w.Level}",
            CardType.Role => w.Role,
            CardType.Level => w.Level.ToString(),
            CardType.Time => $"local {w.LocalHour:00}:{w.LocalMinute:00} · Eorzea {w.EorzeaHour:00}:{w.EorzeaMinute:00}",
            CardType.Weekday or CardType.Schedule => $"{w.Now:dddd HH:mm}",
            CardType.Weather => Weather(w),
            CardType.Mount => w.Has("Mounted") ? (w.Mount.Length > 0 ? w.Mount : "mounted") : "not mounted",
            CardType.Nearby => $"{w.Nearby} players within 30 yalms",
            CardType.NearbyName => w.NearbyNames.Count == 0 ? "nobody within 30 yalms" : $"{w.NearbyNames.Count} nearby",
            CardType.Status => w.OnlineStatus,
            CardType.Target => w.Target == "none" ? "no target" : $"{w.Target}: {w.TargetName}" + (w.TargetJob.Length > 0 ? $" ({w.TargetJob})" : string.Empty),
            CardType.Plugin => Eval.PluginLoaded(card.Value ?? string.Empty) ? "loaded" : "not loaded",
            _ => NowReaction(card, w),
        };
    }

    private static string Weather(World w)
    {
        if (w.Weather.Length == 0) return "unknown here";
        var before = w.WeatherBefore.Length > 0 ? $"was {w.WeatherBefore} · " : string.Empty;
        var next = w.WeatherNext.Length > 0 ? $" · next {w.WeatherNext} in {w.WeatherNextMinutes} min" : string.Empty;
        return $"{before}now {w.Weather}{next}";
    }

    private void Edit(Configuration cfg, FlowItem flow, Card card)
    {
        var here = plugin.Engine.Last;
        switch (card.Type)
        {
            case CardType.State: Combo(cfg, "State", Catalog.States, v => card.Value = v, card.Value); break;
            case CardType.Place: Combo(cfg, "Place", Catalog.Places, v => card.Value = v, card.Value); break;
            case CardType.Duty:
                Combo(cfg, "Kind", Catalog.Duties, v => card.Value = v, card.Value);
                MatchText(cfg, "Or name", v => card.Value = v, card.Value, "duty name, or /regex/");
                if (here.Has("InDuty")) Fill(cfg, card, here.DutyName.Length > 0 ? here.DutyName : here.TerritoryName);
                ImGui.TextDisabled("A name only matches while you are in that duty.");
                break;
            case CardType.Role: EditRoles(cfg, card, here); break;
            case CardType.Target:
                Combo(cfg, "Target", Catalog.Targets, v => card.Value = v, card.Value);
                MatchText(cfg, "Name", v => card.Extra = v, card.Extra, "optional: name, a | b, or /regex/");
                if (here.TargetName.Length > 0 && Ui.Current(here.TargetName, id: "target")) { card.Extra = here.TargetName; cfg.Save(); }
                ImGui.TextDisabled("With a name, the target must also have that name.");
                break;
            case CardType.Group:
            case CardType.Party:
                EditParty(cfg, card);
                break;
            case CardType.Account:
                Combo(cfg, "World", Catalog.Accounts, v => card.Value = v, card.Value);
                if (here.Account.Length > 0) Fill(cfg, card, here.Account);
                break;
            case CardType.Job: EditJobs(cfg, card, here); break;
            case CardType.Zone:
                MatchText(cfg, "Zone", v => card.Value = v, card.Value, "Limsa | #129 | /regex/");
                Fill(cfg, card, here.TerritoryName);
                Ui.Next(Ui.ButtonWidth("Current: id #0000"));
                Fill(cfg, card, "#" + here.TerritoryId, "id #" + here.TerritoryId);
                break;
            case CardType.Region: MatchText(cfg, "Region", v => card.Value = v, card.Value, "La Noscea | /regex/"); Fill(cfg, card, here.RegionName); break;
            case CardType.World: MatchText(cfg, "World", v => card.Value = v, card.Value, "World name"); Fill(cfg, card, here.WorldName); break;
            case CardType.DataCenter: MatchText(cfg, "Data center", v => card.Value = v, card.Value, "Name"); Fill(cfg, card, here.DataCenterName); break;
            case CardType.Character:
                MatchText(cfg, "Character", v => card.Value = v, card.Value, "First Last | First Last@World");
                if (here.CharacterKey.Length > 0) Fill(cfg, card, here.CharacterKey);
                if (cfg.Characters.Count > 0)
                {
                    Ui.Next(Ui.ButtonWidth("Seen..."));
                    Pick(cfg, "Seen", cfg.Characters, v => card.Value = v);
                }
                ImGui.TextDisabled("@World is the home world. Leave it off to match the name on any world.");
                ImGui.TextDisabled("For a flow that belongs to one character, Duplicate it and keep the copies in a folder per character.");
                break;
            case CardType.Plugin:
                Text(cfg, "Plugin", v => card.Value = v, card.Value, "InternalName");
                Pick(cfg, "Installed", Bridges.PluginNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                ImGui.TextDisabled("True while that plugin is loaded.");
                break;
            case CardType.Weekday:
            {
                var days = DayChecks(card.Value, out var changed);
                if (changed) { card.Value = days.Length == 0 ? "sat,sun" : days; cfg.Save(); }
                Text(cfg, "Days", v => card.Value = v, card.Value, "sat,sun or weekday");
                break;
            }
            case CardType.Level:
                Text(cfg, "Compare", v => card.Value = v, card.Value, ">=4  <8  =1  1-4");
                break;
            case CardType.Nearby:
                Text(cfg, "Compare", v => card.Value = v, card.Value, ">=4, empty, few, crowded");
                break;
            case CardType.NearbyName:
                MatchText(cfg, "Names", v => card.Value = v, card.Value, "Name | Other name | /regex/");
                if (here.NearbyNames.Count > 0) Pick(cfg, "Nearby now", here.NearbyNames.Distinct().OrderBy(n => n).ToList(), v => card.Value = v);
                break;
            case CardType.Time:
                Text(cfg, "Range", v => card.Value = v, card.Value, "18:00-06:00 or et 17-22");
                break;
            case CardType.Schedule: EditSchedule(cfg, card); break;
            case CardType.Weather:
                MatchText(cfg, "Weather", v => card.Value = v, card.Value, "Clear Skies | Rain | 7 | /regex/");
                Fill(cfg, card, here.Weather);
                Pick(cfg, "All weathers", GameData.Weathers(), v => card.Value = v);
                break;
            case CardType.Mount:
                MatchText(cfg, "Mount", v => card.Value = v, card.Value, "any, none, flying, a name, or /regex/");
                if (here.Mount.Length > 0) Fill(cfg, card, here.Mount);
                break;
            case CardType.Status:
                statusNames ??= StatusNames();
                MatchText(cfg, "Status", v => card.Value = v, card.Value, "Busy | Away from Keyboard");
                Fill(cfg, card, here.OnlineStatus);
                Ui.Next(Ui.ButtonWidth("Names..."));
                Pick(cfg, "Names", statusNames, v => card.Value = v);
                break;
            case CardType.Housing: EditHousing(cfg, card, here); break;

            case CardType.Command: EditCommand(cfg, flow, card, here); break;
            case CardType.Wait: Int(cfg, "Milliseconds", card.WaitMs, v => card.WaitMs = Math.Max(0, v)); break;
            case CardType.Sound:
            {
                var effect = Math.Clamp(card.Number, 1, 16);
                if (ImGui.SliderInt("Sound", ref effect, 1, 16, "<se.%d>")) { card.Number = effect; cfg.Save(); }
                ImGui.SameLine();
                if (ImGui.SmallButton("Play")) Alerts.Sound(effect);
                ImGui.TextDisabled("Plays only for you.");
                ImGui.TextDisabled($"For others to hear it, use a Command card that sends <se.{effect}> in party or a linkshell.");
                break;
            }
            case CardType.Notice:
                Text(cfg, "Text", v => card.Value = v, card.Value, "Entered {zone}");
                ImGui.TextDisabled("Only you see it, in your chat log.");
                TokenHint(card.Value, here);
                break;
            case CardType.SearchComment:
                Text(cfg, "Comment", v => card.Value = v, card.Value, "In {zone} on {world}");
                if (cfg.CommentTemplates.Count > 0) Pick(cfg, "Templates", cfg.CommentTemplates, v => card.Value = v);
                if (!string.IsNullOrWhiteSpace(card.Value) && !cfg.CommentTemplates.Contains(card.Value.Trim()))
                {
                    if (cfg.CommentTemplates.Count > 0) ImGui.SameLine();
                    if (ImGui.SmallButton("Save as template")) { cfg.CommentTemplates.Add(card.Value.Trim()); cfg.Save(); }
                }
                TokenHint(card.Value, here);
                var filled = Tokens.Fill(card.Value, here);
                if (filled.Length > ChatSender.CommentMax) ImGui.TextColored(Amber, $"Cut to {ChatSender.CommentMax} characters.");
                Ui.Wrapped(Amber, "This is your character's search info comment, the one other players see in /search and on your profile. Starflow does not read the comment you have now, so it does not save or put it back. Add a second comment card to After if you want a different one on the way out.");
                break;
            case CardType.Online:
                Combo(cfg, "Status", Catalog.StatusTokens, v => card.Value = v, card.Value);
                ImGui.TextDisabled("Put back on stop. Statuses with no command, such as mentor, are not put back.");
                break;
            case CardType.Collection:
                Text(cfg, "Collection", v => card.Value = v, card.Value, "Collection name");
                Flag(cfg, card, "Enable", "Enables the collection.", "Disables the collection.");
                ImGui.TextDisabled("Edge action. Add the opposite card to After to undo it.");
                break;
            case CardType.PluginSet:
                Text(cfg, "Plugin", v => card.Value = v, card.Value, "Plugin name");
                Pick(cfg, "Installed", Bridges.PluginNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                Flag(cfg, card, "Enable##plugin", "Enables the plugin.", "Disables the plugin.");
                var keep = card.Permanent;
                if (ImGui.Checkbox("Remember", ref keep)) { card.Permanent = keep; cfg.Save(); }
                ImGui.TextDisabled(keep ? "Saved in the plugin's collection." : "Temporary. Resets when the game restarts.");
                ImGui.TextWrapped("Dalamud may refuse a plugin that sits in more than one collection. Toggle the collection instead.");
                break;
            case CardType.Setting: EditSetting(cfg, card); break;
            case CardType.Glamour:
                Text(cfg, "Design", v => card.Value = v, card.Value, "Design name or id");
                Pick(cfg, "Designs", Bridges.GlamourNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                ImGui.TextDisabled("Applies to you. Revert on stop asks Glamourer to revert your state.");
                break;
            case CardType.GlamourRevert:
                ImGui.TextDisabled("Asks Glamourer to revert your appearance.");
                break;
            case CardType.PenumbraMod: EditMod(cfg, card); break;
            case CardType.PenumbraCollection:
                Text(cfg, "Collection", v => card.Value = v, card.Value, "collection name");
                Pick(cfg, "Collections", Bridges.PenumbraCollections().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), v => card.Value = v);
                ImGui.TextDisabled("Edge action. Assigns your individual collection.");
                break;
            case CardType.PenumbraReset:
                Text(cfg, "Directory", v => card.Option = v, card.Option, "blank resets every temp change Starflow made");
                Text(cfg, "Name", v => card.Value = v, card.Value, "mod name");
                break;
            case CardType.Logout:
            case CardType.CloseGame:
                Flag(cfg, card, "Prompt first", "Starflow puts it in Prompts and waits for a yes.", "Sends straight away.");
                ImGui.TextDisabled("The game may show its own dialog too.");
                break;
            case CardType.Webhook: EditWebhook(cfg, card, here); break;
            default: EditReaction(cfg, card, here); break;
        }
    }
}
