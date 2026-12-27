using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;

namespace Starflow.Windows;

// Editors for the alert cards and the Answer card.
public sealed partial class MainWindow
{
    private bool EditAlertCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Notice:
                EditText(cfg, card, "Text", "Entered {zone}");
                Choice(cfg, "Style", AlertCards.NoticeKeys, AlertCards.NoticeNames, v => card.Option = v, card.Option);
                var tag = card.Flag;
                if (ImGui.Checkbox("Start with [Starflow]", ref tag)) { card.Flag = tag; cfg.Save(); }
                TokenHint(Said(card), here);
                ImGui.TextDisabled("Only you see it. To talk in a channel, use a Command card with /p or /fc.");
                if (!cfg.NotifyInChat) Ui.Wrapped(Amber, "Chat Notices is off in Settings, so this prints nothing.");
                return true;
            case CardType.Toast:
                EditText(cfg, card, "Text", "{tellsender} sent you a tell");
                Choice(cfg, "Style", AlertCards.ToastKeys, AlertCards.ToastNames, v => card.Option = v, card.Option);
                if (ImGui.SmallButton("Test##toast")) Alerts.Toast(Tokens.Fill(Test(card).Value, here), card.Option);
                TokenHint(Said(card), here);
                return true;
            case CardType.Banner:
                EditText(cfg, card, "Text", "Welcome to {zone}");
                Choice(cfg, "Color", AlertCards.BannerKeys, AlertCards.BannerNames, v => card.Option = v, card.Option);
                Seconds(cfg, "Show For", card.Number <= 0 ? 4 : card.Number, 1, 30, v => card.Number = (int)v);
                if (ImGui.SmallButton("Test##banner")) Banner.Show(Tokens.Fill(Test(card).Value, here), card.Option, card.Number);
                TokenHint(Said(card), here);
                ImGui.TextDisabled("Only you see it, and you can click through it.");
                return true;
            case CardType.Flash:
                ImGui.TextWrapped("Flashes the game's taskbar button while you're in another window.");
                return true;
            case CardType.Sound:
                EditSound(cfg, card);
                return true;
            case CardType.Answer:
                EditAnswer(cfg, card, here);
                return true;
            case CardType.PairAnswer:
                EditPairAnswer(cfg, card, here);
                return true;
        }
        return false;
    }

    // Opened from a Sound card. Drawn with the main window.
    private readonly FileDialogManager files = new();

    private void EditSound(Configuration cfg, Card card)
    {
        var kind = Sounds.Kind(card);
        Choice(cfg, "Play", Sounds.Keys, Sounds.Names, v => { if (v != kind) Sounds.Change(card, v); }, kind);
        if (Many(card))
        {
            EditSounds(cfg, card, kind);
            return;
        }
        switch (kind)
        {
            case Sounds.Chat:
            {
                var effect = Math.Clamp(card.Number, 1, 16);
                if (ImGui.SliderInt("Sound", ref effect, 1, 16, "<se.%d>")) { card.Number = effect; cfg.Save(); }
                if (ImGui.SmallButton("Preview")) Alerts.Sound(effect);
                ImGui.TextDisabled($"To let others hear it, use a Command card with <se.{effect}> in party or a linkshell.");
                break;
            }
            case Sounds.Ui:
            {
                var index = Math.Max(0, Sounds.Menu.ToList().IndexOf(card.Number));
                var names = Sounds.Menu.Select(Sounds.MenuName).ToArray();
                if (Ui.Combo("Sound", ref index, names, names.Length)) { card.Number = Sounds.Menu[index]; cfg.Save(); Alerts.MenuSound(card.Number); }
                Tip("Plays as you pick. Hold Ctrl and scroll to go through them.");
                if (ImGui.SmallButton("Preview")) Alerts.MenuSound(card.Number);
                var own = Sounds.Own.GetValueOrDefault(card.Number, string.Empty);
                if (ImGui.InputTextWithHint("Your Name for It", "Bell, chime, error...", ref own, Sounds.NameMost)) { Sounds.Name(card.Number, own); cfg.Save(); }
                Tip("The game only has numbers for these. Your name shows on every card, and the search finds it.");
                ImGui.TextDisabled("As loud as System Sounds in the game's settings.");
                break;
            }
            case Sounds.File:
            {
                Text(cfg, "File", v => card.Value = v, card.Value, @"C:\Sounds\bell.wav");
                if (ImGui.Button("Browse..."))
                    files.OpenFileDialog("Pick a Sound", "Sounds{" + string.Join(',', Sounds.Endings) + "}", (ok, path) =>
                    {
                        if (!ok) return;
                        card.Value = path.Replace('/', '\\');
                        cfg.Save();
                    });
                var volume = Sounds.Volume(card);
                if (ImGui.SliderInt("Volume", ref volume, 0, 100, "%d%%")) { card.Number = Math.Clamp(volume, 0, 100); cfg.Save(); }
                if (ImGui.SmallButton("Preview")) SoundFiles.Play(card.Value, volume, out _);
                ImGui.SameLine();
                if (ImGui.SmallButton("Stop")) SoundFiles.Quiet();
                if (card.Value.Trim().Length > 0 && (Sounds.Problem(card.Value) ?? SoundFiles.Problem(card.Value)) is { } wrong) Ui.Wrapped(Red, wrong);
                ImGui.TextWrapped("The game's own volume does not change it. It plays to the end, even when the flow stops. For a long one, add a Sound card with Stop Your Files to After.");
                ImGui.TextWrapped("The path stays on this PC. Publish and share codes leave it out.");
                break;
            }
            default:
                ImGui.TextWrapped("Stops every sound file Starflow is playing.");
                return;
        }
        RandomTick(cfg, card);
        ImGui.TextDisabled("Plays only for you.");
    }

    private void EditJournal(Configuration cfg, Card card, World here)
    {
        EditText(cfg, card, "Text", "{duty} done in {zone}");
        Text(cfg, "Page", v => card.Option = v, card.Option, JournalBook.Usual);
        Tip("Lines with the same page are kept together, such as Tells or Duties.");
        TokenHint(Said(card), here);
        if (ImGui.SmallButton("Open Journal")) plugin.OpenJournal(string.Empty);
        ImGui.TextDisabled("The date and time are added for you.");
    }

    private static readonly List<ListItem> ChatSounds = Enumerable.Range(1, 16).Select(n => new ListItem(n.ToString(), $"Chat Sound {n}")).ToList();
    private static List<ListItem> MenuSounds => Sounds.Menu.Select(n => new ListItem(n.ToString(), $"Menu Sound {Sounds.MenuName(n)}")).ToList();

    // Several sounds to pick from. Ticking one plays it.
    private void EditSounds(Configuration cfg, Card card, string kind)
    {
        if (kind == Sounds.File)
        {
            if (ImGui.Button("Add Files..."))
                files.OpenFileDialog("Pick Sounds", "Sounds{" + string.Join(',', Sounds.Endings) + "}", (ok, paths) =>
                {
                    if (ok) PutList(cfg, card, [.. RandomPick.Pool(card), .. paths.Select(p => p.Replace('/', '\\'))]);
                }, 0);
            EditList(cfg, card, new ListSpec("Sounds", [], string.Empty) { Name = Sounds.FileName });
            var volume = Sounds.Volume(card);
            if (ImGui.SliderInt("Volume", ref volume, 0, 100, "%d%%")) { card.Number = Math.Clamp(volume, 0, 100); cfg.Save(); }
        }
        else if (kind == Sounds.Ui) EditList(cfg, card, new ListSpec("Sounds", MenuSounds, "Search: 23, window...") { Ticked = i => Alerts.MenuSound(int.Parse(i.Key)) });
        else EditList(cfg, card, new ListSpec("Sounds", ChatSounds, "Search: 1 to 16") { Ticked = i => Alerts.Sound(int.Parse(i.Key)) });

        if (RandomPick.Pool(card).Count > 0 && ImGui.SmallButton("Preview One"))
        {
            var one = Test(card);
            if (kind == Sounds.File) SoundFiles.Play(one.Value, Sounds.Volume(card), out _);
            else if (kind == Sounds.Ui) Alerts.MenuSound(one.Number);
            else Alerts.Sound(one.Number);
        }
        if (kind == Sounds.File)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Stop")) SoundFiles.Quiet();
            if (RandomPick.Pool(card).Select(p => (Sounds.Problem(p) ?? SoundFiles.Problem(p)) is { } wrong ? $"{Sounds.FileName(p)}: {wrong}" : null).FirstOrDefault(w => w is not null) is { } problem)
                Ui.Wrapped(Red, problem);
            ImGui.TextWrapped("The paths stay on this PC. Publish and share codes leave them out.");
        }
        RandomTick(cfg, card);
        ImGui.TextDisabled("Plays only for you.");
    }

    private void EditPairAnswer(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Answer", SyncAsks.Keys, SyncAsks.KeyNames, v => card.Option = v, card.Option);
        Choice(cfg, "In", SyncAsks.PluginKeys, SyncAsks.PluginNames, v => card.Value = v, card.Value);
        Choice(cfg, "From", SyncAsks.WhoKeys, SyncAsks.WhoNames, v => card.Detail = v, card.Detail);
        if (card.Detail == SyncAsks.Names)
            EditPeople(cfg, card, here, "People", "Nobody picked, so nothing is answered.", here.Happened.Where(m => m.Kind == Moments.Sync).Select(m => m.Who),
                whole: true, more: Group("Friends", GameWatch.FriendKeys), none: "Nobody");
        AllowSync(cfg);
        if (card.Option != SyncAsks.Dismiss)
            Ui.Wrapped(Amber, card.Detail == SyncAsks.Anyone ? "Anyone who asks gets paired. Their mods load on your PC, and they see yours." : "Pairing loads their mods on your PC, and they see yours.");
        ImGui.TextWrapped("Pair it with When, Pair Request. A request can come without a name or world. Friends and People I Pick leave those for you.");
    }

    // The same tick as in Settings.
    private static void AllowSync(Configuration cfg)
    {
        var on = cfg.SyncLinks;
        if (!on) Ui.Wrapped(Amber, "Off until you allow it. Sync plugins don't share this, so Starflow reaches into them, and their updates can break it.");
        if (ImGui.Checkbox("Allow Answering Pair Requests", ref on))
        {
            cfg.SyncLinks = on;
            foreach (var link in Bridges.SyncLinks) link.Mend();
            cfg.Save();
        }
        if (!on) return;
        foreach (var link in Bridges.SyncLinks) ImGui.TextDisabled($"{link.Label}: {Bridges.SyncState(link)}");
    }

    private void EditAnswer(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "Answer", Answers.Keys, Answers.Names, v => card.Option = v, card.Option);
        if (Answers.TakesNames(card.Option))
        {
            Who(cfg, card, here, here.Happened.Where(m => m.Kind == Moments.Invited && m.What == "party").Select(m => m.Who));
            if (card.Option == Answers.Join && string.IsNullOrWhiteSpace(card.Extra))
                Ui.Wrapped(Amber, "No names set: this says yes to anyone who invites you.");
            ImGui.TextDisabled("Pair it with When, Invited or Asked, Party. The game may still ask you to confirm.");
        }
        else if (card.Option is Answers.Ready or Answers.NotReady)
        {
            ImGui.TextDisabled("Pair it with When, Invited or Asked, Ready Check.");
            Ui.Wrapped(Amber, "Your party will think you are at the keyboard. Prompt mode asks you first.");
        }
        else
        {
            ImGui.TextDisabled("This is not put back by itself. Add the opposite card to After to undo it.");
        }
        ImGui.TextDisabled("It does not enter duties, trade, or spend anything.");
    }
}
