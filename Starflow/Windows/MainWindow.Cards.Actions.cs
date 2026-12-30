using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;

namespace Starflow.Windows;

// Card editor: action cards (commands, webhooks, game settings, Penumbra mods).
public sealed partial class MainWindow
{
    private void EditCommand(Configuration cfg, FlowItem flow, Card card, World here)
    {
        EditText(cfg, card, "Command", "/echo {zone}");
        if (ImGui.Button("Browse Commands...")) ImGui.OpenPopup("commands");
        Tip("Every game, emote, and plugin command.");
        CommandBrowser(cfg, card);
        var popular = PopularCommands.Find(Bridges.PluginLoaded);
        if (popular.Count > 0)
        {
            ImGui.SameLine();
            Pick(cfg, "For Your Plugins", popular.ConvertAll(p => p.Label), label => card.Value = popular.Find(p => p.Label == label)!.Command);
        }
        if (card.Section == Section.Do && PopularCommands.BackFor(card.Value) is { } back && !PopularCommands.Unfilled(card.Value)
            && !flow.Active(Section.After).Any(c => c.Type == CardType.Command && (c.Value == back || PopularCommands.Of(c.Value)?.Pick == PopularCommands.Of(back)?.Pick)))
        {
            if (ImGui.Button("Undo It in After"))
            {
                var undo = Catalog.Make(Section.After, CardType.Command);
                undo.Value = back;
                flow.Cards.Add(undo);
                cfg.Save();
            }
            Tip("Adds " + back + " to After, so it goes back when the flow stops." + (back.Contains(PopularCommands.Blank, StringComparison.Ordinal) ? " Fill in the one you usually use." : string.Empty));
        }
        EditRepeat(cfg, card);
        if (Catalog.IsReactive(flow) && RandomPick.Each(card).Any(c => Catalog.IsCombatCommand(c.Value)))
            Ui.Wrapped(Red, "A flow that reacts to combat, people, or places can't use actions or macros. Change this card to use the flow.");
        TokenHint(Said(card), here);

        // The widest one, when there are several.
        var heard = RandomPick.Pool(card).Select(GameData.Audience).ToList();
        var audience = Array.Find(["public", "group", "tell"], heard.Contains);
        var repeats = card.Repeat > 1 || flow.Mode == RunMode.Auto;
        if (audience == "public")
            Ui.Wrapped(Red, "This posts in a public channel other players read." + (repeats ? " It can repeat on its own, which reads as spam and can get you reported. Prefer Prompt mode, one repeat, or /echo." : " Prefer /echo for notes to yourself."));
        else if (audience == "group")
            Ui.Wrapped(Amber, "This posts to your party, FC, or a linkshell." + (repeats ? " It can repeat on its own; make sure the group wants that." : string.Empty));
        else if (audience == "tell")
            Ui.Wrapped(Amber, "This sends a tell to another player." + (repeats ? " Repeating tells read as harassment." : string.Empty));
    }

    // Off for most commands, so the count and the time only show once it is ticked.
    private static void EditRepeat(Configuration cfg, Card card)
    {
        var repeat = card.Repeat > 1;
        if (ImGui.Checkbox("Repeat", ref repeat))
        {
            card.Repeat = repeat ? 2 : 1;
            if (!repeat) card.WaitMs = BasicCards.UsualGapMs;
            cfg.Save();
        }
        Tip("Send this command more than once.");
        if (repeat)
        {
            ImGui.Indent();
            Int(cfg, "Times", card.Repeat, v => card.Repeat = Math.Clamp(v, 2, 30));
            Seconds(cfg, "Time Between", card.WaitMs / 1000f, 0, 86400, v => card.WaitMs = (int)MathF.Round(v * 1000), false, "From one to the next. The card after this one waits as long too.");
            ImGui.Unindent();
        }
        else if (card.WaitMs > BasicCards.UsualGapMs)
        {
            // Set before Repeat was a tick, or by an import. It still counts, so it shows.
            ImGui.TextDisabled($"The next card waits {Timing.SayMs(card.WaitMs)}.");
            ImGui.SameLine();
            if (ImGui.SmallButton("Don't Wait")) { card.WaitMs = BasicCards.UsualGapMs; cfg.Save(); }
        }
    }

    private static void EditWait(Configuration cfg, Card card)
    {
        var random = Timing.Varies(card);
        Seconds(cfg, random ? "At Least" : "Wait", card.WaitMs / 1000f, 0, 86400, v =>
        {
            card.WaitMs = (int)MathF.Round(v * 1000);
            // Pushed past the longest time, the two stay apart, so the box does not jump back to a plain wait.
            if (random && card.Number <= card.WaitMs) card.Number = card.WaitMs + 1000;
        }, false);
        if (random) Seconds(cfg, "At Most", card.Number / 1000f, 0, 86401, v => card.Number = Math.Max((int)MathF.Round(v * 1000), card.WaitMs + 10), false);
        if (ImGui.Checkbox("Random Length", ref random)) { card.Number = random ? card.WaitMs + 2000 : 0; cfg.Save(); }
        Tip("A new length between the two each time.");
    }

    private void CommandBrowser(Configuration cfg, Card card)
    {
        if (!ImGui.BeginPopup("commands")) return;
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(360);
        ImGui.InputTextWithHint("##find", "Search commands and descriptions", ref commandFilter, 60);
        var list = GameData.Commands()
            .Where(c => commandFilter.Length == 0 || c.Command.Contains(commandFilter, StringComparison.OrdinalIgnoreCase) || c.Help.Contains(commandFilter, StringComparison.OrdinalIgnoreCase))
            .Take(300)
            .ToList();
        ImGui.BeginChild("cmds", new Vector2(560, 360), false);
        foreach (var command in list)
        {
            if (ImGui.Selectable($"{command.Command}##{command.Source}{command.Command}"))
            {
                if (Many(card)) PutList(cfg, card, [.. RandomPick.Pool(card), command.Command]);
                else
                {
                    card.Value = command.Command + " ";
                    cfg.Save();
                }
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine(150);
            ImGui.TextDisabled(command.Source == "Plugin" ? "[plugin] " + command.Help : command.Help);
        }
        if (list.Count == 0) ImGui.TextDisabled("Nothing matches.");
        ImGui.EndChild();
        ImGui.EndPopup();
    }

    private void EditWebhook(Configuration cfg, Card card, World here)
    {
        Text(cfg, "URL", v => card.Value = v, card.Value, "https://discord.com/api/webhooks/...");
        if (card.Value.Length > 0 && !WebhookText.ValidUrl(card.Value, out var urlError)) ImGui.TextColored(Red, urlError);
        Text(cfg, "Content Type", v => card.Option = v, card.Option ?? string.Empty, "application/json");
        ImGui.TextUnformatted("Body");
        var body = card.Extra ?? string.Empty;
        if (Ui.Paragraph("##body", "{\"content\": \"In {zone} as {job}\"}", ref body, 8000, new Vector2(-1, 140))) { card.Extra = body; cfg.Save(); }
        if (ImGui.SmallButton("Discord Template")) { card.Extra = WebhookText.DiscordTemplate; card.Option = "application/json"; cfg.Save(); }
        Tip("Discord wants {\"content\": \"...\"}. Anything else that takes a POST works too; write the body it expects.");
        Ui.Next(Ui.ButtonWidth("Send Test"));
        if (ImGui.SmallButton("Send Test") && WebhookText.ValidUrl(card.Value, out _))
        {
            var sent = Webhook.Send(card, here);
            pickMessage = sent.Ok ? "Sent. A failure would show in chat." : sent.Detail;
        }
        if (pickMessage.Length > 0) ImGui.TextDisabled(pickMessage);
        var type = string.IsNullOrWhiteSpace(card.Option) ? "application/json" : card.Option;
        var json = type.Contains("json", StringComparison.OrdinalIgnoreCase);
        var filled = WebhookText.FillBody(card.Extra ?? string.Empty, here, json);
        var jsonError = WebhookText.JsonError(filled, type);
        if (jsonError is not null) Ui.Wrapped(Red, "Not valid JSON after tokens fill: " + jsonError);
        TokenHint(card.Extra ?? string.Empty, here);
        ImGui.TextDisabled("Keep this URL private. Anyone who has it can post there.");
    }

    private void EditSetting(Configuration cfg, Card card)
    {
        var section = card.Option == "Ui" ? 1 : 0;
        string[] sections = ["System", "Ui"];
        if (Ui.Combo("Section", ref section, sections, sections.Length))
        {
            card.Option = section == 1 ? "Ui" : "System";
            cfg.Save();
        }

        ImGui.InputTextWithHint("Find", "type part of a name", ref optionFilter, 40);
        Tip("Matches the option name or what it does, such as shadow or chat bubble.");
        var names = Actions.OptionNames(card.Option)
            .Where(n => optionFilter.Length == 0 || n.Contains(optionFilter, StringComparison.OrdinalIgnoreCase) || OptionGuide.Describe(n).Text.Contains(optionFilter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Take(1000)
            .ToArray();
        if (ImGui.BeginCombo("Option", card.Value.Length > 0 ? card.Value : "pick one"))
        {
            foreach (var name in names)
            {
                var guide = OptionGuide.Describe(name);
                if (ImGui.Selectable($"{name}##opt", name == card.Value))
                {
                    card.Value = name;
                    probeMessage = string.Empty;
                    cfg.Save();
                }
                if (ImGui.IsItemHovered()) Ui.Tip($"{guide.Group}: {guide.Text}");
            }
            ImGui.EndCombo();
        }
        Ui.Next(Ui.ButtonWidth("Look Up Options"));
        if (ImGui.SmallButton("Look Up Options")) plugin.OpenHelp("options");
        Tip("Every option with what it does, in the help window.");
        Text(cfg, "Name", v => card.Value = v, card.Value, "Config option");
        Text(cfg, "Value", v => card.Extra = v, card.Extra, "0");

        if (Fades.Can(card.Value))
            Seconds(cfg, "Fade Over", card.WaitMs / 1000f, 0, Fades.Most / 1000f, v => card.WaitMs = (int)MathF.Round(v * 1000), false, "0 changes it at once. Putting it back takes as long.");

        if (card.Value.Length > 0 && !Actions.RealOption(card.Option, card.Value))
            ImGui.TextColored(Red, $"{card.Value} is not a real option.");
        else if (card.Value.Length > 0)
        {
            ImGui.TextDisabled("Now: " + Actions.ReadOption(card.Option, card.Value));
            if (ImGui.SmallButton("Can Starflow Write This?"))
            {
                var access = Actions.Probe(card.Option, card.Value, out var detail);
                probeMessage = $"{access}: {detail}";
            }
            Tip("Checks that this option can be changed. Nothing changes.");
            Ui.Next(Ui.ButtonWidth("Check Every Option"));
            if (ImGui.SmallButton("Check Every Option") && ImGui.GetIO().KeyShift) probeMessage = Actions.ProbeAll();
            Tip("Hold Shift and click. Tests every option and saves a report. Nothing changes, but the screen may flicker.");
            if (probeMessage.Length > 0) ImGui.TextWrapped(probeMessage);
        }
        if (card.Value.Length > 0)
        {
            var guide = OptionGuide.Describe(card.Value);
            ImGui.TextDisabled(guide.Group);
            ImGui.TextWrapped(guide.Text);
        }
    }

    private void EditMod(Configuration cfg, Card card)
    {
        ImGui.InputTextWithHint("Find mod", "type part of a name", ref modFilter, 60);
        var mods = Bridges.Mods()
            .Where(m => modFilter.Length == 0 || m.Name.Contains(modFilter, StringComparison.OrdinalIgnoreCase) || m.Dir.Contains(modFilter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .Take(300)
            .ToList();
        var labels = mods.Select(m => m.Name == m.Dir ? m.Name : $"{m.Name}  ·  {m.Dir}").ToArray();
        var at = mods.FindIndex(m => m.Dir == card.Option);
        var pick = Math.Max(0, at);
        if (labels.Length > 0 && Ui.Combo("Mod", ref pick, labels, labels.Length))
        {
            card.Option = mods[pick].Dir;
            card.Value = mods[pick].Name;
            card.Extra = string.Empty;
            cfg.Save();
        }
        if (labels.Length == 0) ImGui.TextDisabled("Penumbra lists no mods, or is not loaded.");
        Text(cfg, "Directory", v => card.Option = v, card.Option, "mod directory");

        var inherit = card.Inherit;
        if (ImGui.Checkbox("Inherit", ref inherit)) { card.Inherit = inherit; cfg.Save(); }
        Tip("Use the parent collection's settings for this mod.");
        if (!card.Inherit)
        {
            Ui.Next(Ui.CheckWidth("Enabled"));
            var on = card.Flag;
            if (ImGui.Checkbox("Enabled", ref on)) { card.Flag = on; cfg.Save(); }
            Int(cfg, "Priority", card.Number, v => card.Number = v);
        }
        var permanent = card.Permanent;
        if (ImGui.Checkbox("Permanent", ref permanent)) { card.Permanent = permanent; cfg.Save(); }
        ImGui.TextDisabled(permanent ? "Writes your collection. Revert writes the old values back." : "Temporary. Revert removes Starflow's temporary setting.");

        if (ImGui.Button("Read Current") && card.Option.Length > 0)
        {
            if (Bridges.TryReadMod(card.Option, card.Value, out var now, out var error))
            {
                card.Flag = now.Enabled;
                card.Number = now.Priority;
                card.Inherit = now.Inherit;
                card.Extra = ModOptions.Format(now.Settings);
                pickMessage = "Copied the mod's current settings.";
                cfg.Save();
            }
            else pickMessage = error;
        }
        if (pickMessage.Length > 0) ImGui.TextWrapped(pickMessage);

        if (card.Inherit || card.Option.Length == 0) return;
        var groups = Bridges.ModGroups(card.Option, card.Value);
        if (groups.Count == 0) return;
        ImGui.Separator();
        ImGui.TextDisabled("Options. Unticked groups keep what the mod has.");
        var chosen = ModOptions.Parse(card.Extra);
        var changed = false;
        foreach (var (group, (options, type)) in groups)
        {
            ImGui.PushID(group);
            var use = chosen.ContainsKey(group);
            if (ImGui.Checkbox(group, ref use))
            {
                if (use) chosen[group] = options.Length > 0 && type == 0 ? [options[0]] : [];
                else chosen.Remove(group);
                changed = true;
            }
            if (use && chosen.TryGetValue(group, out var picked))
            {
                ImGui.Indent();
                if (type == 0)
                {
                    var index = Math.Max(0, Array.IndexOf(options, picked.FirstOrDefault()));
                    if (options.Length > 0 && Ui.Combo("##single", ref index, options, options.Length))
                    {
                        chosen[group] = [options[index]];
                        changed = true;
                    }
                }
                else
                {
                    foreach (var option in options)
                    {
                        var on = picked.Contains(option);
                        if (!ImGui.Checkbox(option, ref on)) continue;
                        if (on) picked.Add(option); else picked.Remove(option);
                        changed = true;
                    }
                }
                ImGui.Unindent();
            }
            ImGui.PopID();
        }
        if (changed)
        {
            card.Extra = ModOptions.Format(chosen);
            cfg.Save();
        }
    }

    // The text, and the other choices on the recruitment form if you want them set too.
    private void EditPartyFinder(Configuration cfg, Card card, World here)
    {
        EditText(cfg, card, "Comment", "Venue open in {zone}, ward {ward}!");
        if (here.PartyFinderComment.Length > 0 && !Many(card) && Ui.Current(PartyFinderText.Fit(here.PartyFinderComment), id: "pf"))
        {
            card.Value = PartyFinderText.Fit(here.PartyFinderComment);
            cfg.Save();
        }
        TokenHint(Said(card), here);
        if (RandomPick.Pool(card).Exists(v => PartyFinderText.TooLong(Tokens.Fill(v, here)))) ImGui.TextColored(Amber, "Too long for Party Finder, so the end is cut off.");

        var setup = PartyFinderText.Read(card.Extra);
        var duty = PartyFinderText.ReadDuty(card.Extra);
        var too = setup is not null;
        if (ImGui.Checkbox("Set the Other Choices Too", ref too))
        {
            Put(too ? PartyFinder.Current() ?? new(0, false, 2, false, false) : null, duty);
        }
        Ui.Tip("Starts from what is on your recruitment form now. The password is left as it is.");
        if (setup is not null && too)
        {
            var goal = setup.Objective;
            if (Ui.Combo("Objective", ref goal, PartyFinderText.Objectives, PartyFinderText.Objectives.Length)) Keep(setup with { Objective = goal });
            for (var i = 0; i < PartyFinderText.Languages.Length; i++)
            {
                if (i > 0) Next(Ui.CheckWidth(PartyFinderText.Languages[i]));
                var on = (setup.Speaks & (1 << i)) != 0;
                // One language has to stay on.
                if (ImGui.Checkbox(PartyFinderText.Languages[i], ref on) && (setup.Speaks ^ (1 << i)) != 0) Keep(setup with { Speaks = setup.Speaks ^ (1 << i) });
            }
            var (beginners, world, jobs) = (setup.Beginners, setup.WorldOnly, setup.OnePerJob);
            if (ImGui.Checkbox("Beginners Welcome", ref beginners)) Keep(setup with { Beginners = beginners });
            if (ImGui.Checkbox("Your World Only", ref world)) Keep(setup with { WorldOnly = world });
            if (ImGui.Checkbox("One Player per Job", ref jobs)) Keep(setup with { OnePerJob = jobs });
        }
        var goal2 = duty is not null;
        if (ImGui.Checkbox("Set the Duty Too", ref goal2))
        {
            if (!goal2) Put(setup, null);
            else if (PartyFinder.Duty() is { } now) Put(setup, now);
            else Plugin.Notify("Open Party Finder, press Recruit Members, and pick a duty there first.");
        }
        Ui.Tip("Takes the duty, the party size, and who each spot is open to from your recruitment form.");
        if (duty is not null)
        {
            ImGui.Text(PartyFinderText.Say(duty));
            ImGui.SameLine();
            if (ImGui.SmallButton("Use the One on the Form") && PartyFinder.Duty() is { } now) Put(setup, now);
            Ui.Tip("Pick a duty on the recruitment form, then press this.");
        }
        ImGui.TextWrapped("Fills in the recruitment form. You still open Party Finder, press Recruit Members, and post it yourself.");
        ImGui.TextDisabled("To do it every time, use Game Window: Party Finder in When.");

        void Keep(PartyFinderText.Setup to) => Put(to, duty);
        void Put(PartyFinderText.Setup? to, PartyFinderText.Goal? with) { card.Extra = PartyFinderText.Join(to, with); cfg.Save(); }
    }

    private void EditGearSet(Configuration cfg, Card card)
    {
        var sets = Wardrobe.Sets();
        var rows = sets.Select(s => new ListItem(s.Key, s.Key, string.Empty, $"{s.Job}, item level {s.ItemLevel}", s.Job)).ToList();
        EditNames(cfg, card, new ListSpec("Gear Sets", rows, "Search: a name or job") { Empty = "Your gear sets aren't loaded yet." }, () =>
        {
            Text(cfg, "Gear Set", v => card.Value = v, card.Value, "A name, a number, or a job like WHM");
            Pick(cfg, "Gear Sets", [.. sets.Select(s => s.Key)], v => card.Value = v);
            if (Wardrobe.Worn() is { } on && Ui.Current(on.Key, id: "gear")) { card.Value = on.Key; cfg.Save(); }
        });
        if (card.Value.Trim().Length > 0 && sets.Count > 0 && RandomPick.Pool(card).Exists(v => GearSets.Find(v, sets) is null)) ImGui.TextColored(Amber, "You have no gear set by that name.");
        ImGui.TextWrapped("In a fight, it waits until the fight is over. Some duties don't let you change jobs.");
    }

    private static void EditHudLayout(Configuration cfg, Card card)
    {
        var index = HudLayouts.Of(card) - 1;
        if (Ui.Combo("Layout", ref index, HudLayouts.Names, HudLayouts.Names.Length)) { card.Number = index + 1; cfg.Save(); }
        if (Wardrobe.Layout() is > 0 and var now) ImGui.TextDisabled($"You're on layout {now}.");
    }
}
