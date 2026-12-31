using System;
using System.Globalization;
using System.Linq;
using Dalamud.Game.Config;

namespace Starflow;

// Look is asked again a few seconds later, and says what went wrong, or null.
// Ask is the card the prompt runs on a yes, when that is not the card itself.
// Set is what the slot says from now on, when that can't be read back right away.
internal readonly record struct ActResult(bool Ok, string Detail, string? SlotKey = null, string? Original = null, bool NeedsConfirm = false, Func<string?>? Look = null, Card? Ask = null, string? Set = null);

internal static class Actions
{
    public static readonly Fades Fader = new();

    // By is the flow's name, for the list of saved values.
    public static ActResult Run(Card card, World world, bool confirmed = false, string by = "")
    {
        try
        {
            return card.Type switch
            {
                CardType.Command => Tokens.HeadIsToken(card.Value) ? new ActResult(false, "The command word has to be typed, not a token.") : Cmd(Tokens.Fill(card.Value, world)),
                CardType.Wait => new ActResult(true, "Wait"),
                CardType.WaitUntil => new ActResult(true, WaitUntil.Over(card, world) ? "It is already so, so there would be no wait." : "It would wait now."),
                CardType.Notice => Note(card, Tokens.Fill(card.Value, world).Trim()),
                CardType.Toast => Show(Tokens.Fill(card.Value, world).Trim(), text => Alerts.Toast(text, card.Option)),
                CardType.Banner => Show(Tokens.Fill(card.Value, world).Trim(), text => Banner.Show(text, card.Option, card.Number)),
                CardType.Flash => Flash(world),
                CardType.OnlyIf => new ActResult(true, Branch.Holds(card, world) ? "True right now, so the cards below would run." : "Not true right now, so the cards below would be skipped."),
                CardType.Otherwise or CardType.EitherWay or CardType.Again or CardType.Ask => new ActResult(true, "This one works while its flow runs. Use Try It to see it."),
                CardType.TimerSet => SetTimer(card, world),
                CardType.CopyText => Show(Tokens.Fill(card.Value, world).Trim(), text => Dalamud.Bindings.ImGui.ImGui.SetClipboardText(text)),
                CardType.OpenLink => OfferLink(card, world),
                CardType.Journal => Journal.Add(JournalBook.PageOf(card), Tokens.Fill(card.Value, world).Trim()),
                CardType.Sound => PlaySound(card),
                CardType.Answer => Answers.Command(card, world, out var e4) is { } answer ? Cmd(answer) : new ActResult(false, e4),
                CardType.PairAnswer => Bridges.AnswerSync(card),
                CardType.SaveValue => Remember(card, world, by),
                CardType.Moodle => Moodle(card, world),
                CardType.MoodleKeep => world.Moodles is null ? new ActResult(false, "Moodles is not answering. Is it on?")
                    : new ActResult(true, $"Watching {Moodles.Group(card.Extra).Count} Moodles"),
                CardType.SearchComment => Comment(card, world),
                CardType.PartyFinder => Recruit(card, world),
                CardType.Setting => SetOption(card),
                CardType.Online => SetStatus(card, world),
                CardType.Collection => Collection(card),
                CardType.PluginSet => PluginSet(card),
                CardType.Glamour => Glamour(card),
                CardType.GlamourRevert => GlamourRevert(),
                CardType.GlamourItem or CardType.GlamourShow => Bridges.RunLook(card),
                CardType.MoodleMade => Bridges.RunMadeMoodle(card, world),
                CardType.PlateLine or CardType.PlateMark or CardType.PlatePart => Plates.Run(card, world),
                CardType.PenumbraMod => Mod(card),
                CardType.PenumbraCollection => ModCollection(card),
                CardType.PenumbraReset => Fail(Bridges.ResetTemp(card.Option, card.Value, out var e2), card.Label, e2),
                CardType.Logout => Leave(card, "/logout", confirmed),
                CardType.CloseGame => Leave(card, "/shutdown", confirmed),
                CardType.Webhook => Webhook.Send(card, world),
                CardType.Lifestream => Fail(Bridges.Lifestream(Tokens.Fill(card.Value, world), out var e3), card.Label, e3),
                CardType.PluginControl => Control(card),
                CardType.Speak => Speak(card, world),
                CardType.PluginCall => Call(card, world),
                CardType.Minion => OwnedThing.Minions.Run(card),
                CardType.MountUse => OwnedThing.Mounts.Run(card),
                CardType.AccessoryUse => OwnedThing.Accessories.Run(card),
                CardType.Title => Title(card, world),
                CardType.BardMute => BardMute.Mute(card, world),
                CardType.GearSet => Wardrobe.Wear(card.Value),
                CardType.HudLayout => Wardrobe.ShowLayout(HudLayouts.Of(card)),
                CardType.Walk => Wardrobe.Walk(card.Flag),
                CardType.DoorCount => CountDoor(card, world),
                CardType.SongStep => StepSong(card),
                CardType.PlayerAction => PlayerActions.Run(card, world, confirmed),
                _ => new ActResult(false, "Unknown card " + card.Type),
            };
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Action failed: {Type}", card.Type);
            return new ActResult(false, $"{card.Label}: {ex.Message}");
        }
    }

    // The game only knows your comment once it has loaded it, and a blank one looks the same as one that isn't there yet.
    private static ActResult Comment(Card card, World world)
    {
        var (command, before) = (ChatSender.Comment(Tokens.Fill(card.Value, world)), world.SearchComment.Trim());
        if (!ChatSender.TrySend(command, out var error)) return new ActResult(false, error);
        if (!card.Back) return new ActResult(true, command);
        return before.Length == 0
            ? new ActResult(true, command + ". No old comment to put back later: it was blank, or the game hadn't loaded it")
            : new ActResult(true, command, Leftovers.Comment, before, Set: ChatSender.CommentText(command));
    }

    private static ActResult ModCollection(Card card)
    {
        var before = Bridges.OwnCollection();
        if (!Bridges.SetPenumbraCollection(card.Value, out var error)) return new ActResult(false, error);
        return new ActResult(true, card.Label, before is null || !card.Back ? null : Leftovers.ModCollection, before);
    }

    // What a slot says now, for telling a change of yours from one a flow left behind. Null when it can't be read, or
    // doesn't last past a logout anyway.
    public static string? Now(string key, World world)
    {
        if (key.StartsWith("setting:", StringComparison.Ordinal)) return key.Split(':', 3) is { Length: 3 } bits && ReadOption(bits[1], bits[2]) is { Length: > 0 } value ? value : null;
        if (key.StartsWith("plugin:", StringComparison.Ordinal)) return OnOff(Bridges.PluginOn(key["plugin:".Length..]));
        if (key.StartsWith("collection:", StringComparison.Ordinal)) return OnOff(Bridges.CollectionOn(key["collection:".Length..]));
        if (Outfit.IsSlot(key)) return Bridges.LookNow(key);
        if (key.StartsWith(MadeMoodles.Slot, StringComparison.Ordinal)) return OnOff(Bridges.MadeOn(key));
        return key switch
        {
            Leftovers.Comment => world.SearchComment.Trim() is { Length: > 0 } comment ? comment : null,
            Leftovers.ModCollection => Bridges.OwnCollection(),
            GearSets.Slot => Wardrobe.Worn()?.Key,
            CardType.Walk => Wardrobe.Walking(),
            HudLayouts.Slot => Wardrobe.Layout() is > 0 and var layout ? layout.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            _ => null,
        };
    }

    private static string? OnOff(bool? on) => on is { } known ? known ? "on" : "off" : null;

    private static ActResult Recruit(Card card, World world)
    {
        var text = PartyFinderText.Fit(Tokens.Fill(card.Value, world));
        if (text.Length == 0) return new ActResult(false, "There is no text to fill in.");
        if (!PartyFinder.Fill(text, PartyFinderText.Read(card.Extra), PartyFinderText.ReadDuty(card.Extra), out var error)) return new ActResult(false, error);
        var open = WindowTable.Open(world.Windows, "Party Finder Setup");
        return new ActResult(true, $"Party Finder text is ready: {text}" + (open ? " Close the recruitment window and open it again to see it." : string.Empty));
    }

    public static bool Restore(string key, string original, out string error)
    {
        error = string.Empty;
        if (key.StartsWith("setting:", StringComparison.Ordinal))
        {
            var bits = key.Split(':', 3);
            if (bits.Length < 3) return false;
            if (original.Length == 0)
            {
                error = $"No saved value for {bits[2]}.";
                return false;
            }
            if (Fader.PutBack(key, ReadOption(bits[1], bits[2]), original, v => WriteSetting(bits[1], bits[2], v, out _, out _))) return true;
            return WriteSetting(bits[1], bits[2], original, out _, out error);
        }

        if (key == "status")
        {
            var current = Plugin.Instance.Engine.Last.OnlineStatus;
            var cmd = original == "online" ? ChatSender.StatusOff(current) : ChatSender.StatusCommand(original);
            if (cmd is null) return original == "online";
            return ChatSender.TrySend(cmd, out error);
        }

        if (key.StartsWith("plugin:", StringComparison.Ordinal) || key.StartsWith("collection:", StringComparison.Ordinal))
            return Bridges.PutBackSwitch(key, original, out error);

        if (Array.Find(OwnedThing.All, t => t.Slot == key) is { } thing) return thing.PutBack(original, out error);

        if (key.StartsWith(BardSpots.Slot, StringComparison.Ordinal))
        {
            BardMute.Hear(key[BardSpots.Slot.Length..]);
            return true;
        }

        if (key == Leftovers.Comment) return ChatSender.TrySend(ChatSender.Comment(original), out error);
        if (key == Leftovers.ModCollection) return Bridges.PutBackCollection(original, out error);

        if (key is GearSets.Slot or HudLayouts.Slot or CardType.Walk) return Wardrobe.PutBack(key, original, out error);

        if (key == "glamour") return Bridges.RevertGlamour(out error);
        // Until the next gear change, so your own gear shows again by itself from then on.
        if (Outfit.IsSlot(key)) return Bridges.SetLook(key, original, false, out error);
        if (key.StartsWith(MadeMoodles.Slot, StringComparison.Ordinal)) return Bridges.TakeOffMade(key, out error);
        if (key.StartsWith(PlateCards.Slot, StringComparison.Ordinal))
        {
            Plates.Drop(key);
            return true;
        }

        if (key == "title")
        {
            OwnNameplate.Set(Titles.Kept(original));
            return true;
        }
        if (key == "title:honorific") return Bridges.ClearHonorific(out error);

        if (key is Bridges.SongSlot or "yesalready" || key.StartsWith(Bridges.ProfileSlot, StringComparison.Ordinal) || key.StartsWith("yesalready:", StringComparison.Ordinal) || key.StartsWith("pandora:", StringComparison.Ordinal))
            return Bridges.RestoreControl(key, original, out error);

        if (key.StartsWith("moodle:", StringComparison.Ordinal)) return Bridges.PutBackMoodles(key, original, out error);

        if (key.StartsWith("call:", StringComparison.Ordinal))
            return Bridges.CallBack(key["call:".Length..].Split('\n')[0], original, out error);

        if (key.StartsWith("penumbra:", StringComparison.Ordinal))
        {
            var dir = key["penumbra:".Length..];
            var parts = (original ?? string.Empty).Split('|', 3);
            var name = parts.Length > 1 ? parts[1] : string.Empty;
            if (parts[0] == "temp") return Bridges.ResetTemp(dir, name, out error);
            if (parts[0] == "perm" && parts.Length == 3 && Bridges.Unpack(parts[2]) is { } state)
                return Bridges.WritePermanent(dir, name, state, state.Settings, out error);
            error = "No saved Penumbra state.";
            return false;
        }

        error = "Nothing to restore for " + key;
        return false;
    }

    private static ActResult Fail(bool ok, string detail, string error) => new(ok, ok ? detail : error);

    private static ActResult Cmd(string command)
    {
        var ok = ChatSender.TrySend(command, out var error);
        return new ActResult(ok, ok ? command : error);
    }

    private static ActResult Title(Card card, World world)
    {
        var look = Titles.Of(card, world);
        if (look.Text.Length == 0) return new ActResult(false, "The title came out blank.");
        if (Titles.ByHonorific(card))
        {
            titleAt = Environment.TickCount64;
            return Bridges.SetHonorific(look, out var error) ? new ActResult(true, look.Text, Titles.Slot(card), string.Empty) : new ActResult(false, error);
        }
        var before = Titles.Keep(OwnNameplate.Now);
        OwnNameplate.Set(look);
        return new ActResult(true, look.Text, Titles.Slot(card), before);
    }

    private static long titleAt;

    // While its flow is on, a title follows its tokens. Honorific also forgets it on a zone change, so it is looked at
    // every few seconds and set again.
    public static void KeepUp(Card card, World world)
    {
        if (card.Type == CardType.MoodleMade) { Bridges.KeepMadeMoodle(card, world); return; }
        if (card.Type is CardType.PlateLine or CardType.PlateMark) { Plates.Show(card, world, out _); return; }
        var look = Titles.Of(card, world);
        if (look.Text.Length == 0) return;
        if (!Titles.ByHonorific(card))
        {
            OwnNameplate.Set(look);
            return;
        }
        if (Environment.TickCount64 - titleAt < 3000) return;
        titleAt = Environment.TickCount64;
        if (Bridges.HonorificTitle() is { } now && now != look.Text) Bridges.SetHonorific(look, out _);
    }

    private static ActResult Moodle(Card card, World world)
    {
        var ok = Bridges.RunMoodle(card, Tokens.Fill(card.Value, world).Trim(), out var slot, out var original, out var detail);
        return new ActResult(ok, detail, ok ? slot : null, original);
    }

    // Keeps a value for later. The engine writes it to disk.
    private static ActResult Remember(Card card, World world, string by)
    {
        var saved = Plugin.Instance.Configuration.Saved;
        var who = card.Flag ? string.Empty : world.CharacterKey;
        var name = SavedValues.Clean(card.Option);
        if (name.Length == 0) return new ActResult(false, "It has no name.");
        var how = SavedValues.How(card);
        if (how == SaveHow.Clear) return new ActResult(true, SavedValues.Clear(saved, name, who) ? $"Cleared {name}" : $"{name} was already clear");
        if (ValueOf(card, world, how, out var error) is not { } value) return new ActResult(false, error);
        SavedValues.Set(saved, name, value, who, by, DateTime.UtcNow);
        return new ActResult(true, $"{name} = {CardTable.Clip(value)}");
    }

    // While its flow is on. A blank is skipped, so logging out or a plugin reloading does not wipe the last real value.
    public static bool Follow(Card card, World world, string by)
    {
        var how = SavedValues.How(card);
        if (!SavedValues.CanFollow(how) || ValueOf(card, world, how, out _) is not { } value || string.IsNullOrWhiteSpace(value)) return false;
        return SavedValues.Set(Plugin.Instance.Configuration.Saved, card.Option, value, card.Flag ? string.Empty : world.CharacterKey, by, DateTime.UtcNow);
    }

    private static string? ValueOf(Card card, World world, SaveHow how, out string error)
    {
        error = string.Empty;
        switch (how)
        {
            case SaveHow.Add:
                if (SavedValues.Add(world.SavedText(card.Option), Tokens.Fill(card.Value, world), out var sum)) return sum;
                error = $"{card.Value} is not a number.";
                return null;
            case SaveHow.Ask:
                var answer = Bridges.Ask(card.Value, card.Extra, card.Part);
                error = answer.Error;
                return answer.Ok ? answer.Text : null;
            case SaveHow.Setting:
                error = Bridges.Settings.Loading(card.Value) ? $"Still reading {card.Value}'s settings." : $"{card.Value} has no saved setting {card.Extra}.";
                return Bridges.Settings.Read(card.Value, card.Extra);
            default:
                return Tokens.Fill(card.Value, world);
        }
    }

    private static ActResult Control(Card card)
    {
        var ok = Bridges.Control(card, out var original, out var detail);
        var key = ok && original.Length > 0 ? Engine.ControlSlot(card) : null;
        return new ActResult(ok, detail, key, key is null ? null : original);
    }

    // A function another plugin shares. With a read-back set, the old value is read first and put back on stop.
    private static ActResult Call(Card card, World world)
    {
        var ok = Bridges.Call(card, text => Tokens.Fill(text, world), out var original, out var detail);
        return new ActResult(ok, detail, original is null ? null : Engine.CallSlot(card), original);
    }

    // Spoken through Windows speech, only for you. Falls back to a chat sound where speech is missing.
    private static ActResult Speak(Card card, World world)
    {
        var text = Tokens.Fill(card.Value, world).Trim();
        if (text.Length == 0) return new ActResult(false, "Nothing to say.");
        if (card.Option == Voices.Edge)
        {
            if (Bridges.SayWithEdge(text)) return new ActResult(true, "Said: " + text);
            if (!Speech.Available) return new ActResult(false, "EdgeTTS isn't on, and Windows speech is missing here.");
        }
        if (Speech.Say(text, card.Number <= 0 ? 100 : card.Number, out var error)) return new ActResult(true, "Said: " + text);
        Alerts.Sound(card.Extra.Length > 0 && int.TryParse(card.Extra, out var se) ? Math.Clamp(se, 1, 16) : 1);
        return new ActResult(true, $"{error} Played a sound instead.");
    }

    private static ActResult PlaySound(Card card)
    {
        if (Sounds.Gap(card) is { } gap) return new ActResult(false, $"It needs a {gap}.");
        switch (Sounds.Kind(card))
        {
            case Sounds.Ui: Alerts.MenuSound(card.Number); break;
            case Sounds.Stop: SoundFiles.Quiet(); break;
            case Sounds.File:
                // The file is opened on another thread, so what went wrong is only known a moment later.
                var path = card.Value;
                return SoundFiles.Play(path, Sounds.Volume(card), out var error) ? new ActResult(true, card.Label, Look: () => SoundFiles.Problem(path)) : new ActResult(false, error);
            default: Alerts.Sound(card.Number); break;
        }
        return new ActResult(true, card.Label);
    }

    private static ActResult Note(Card card, string text)
    {
        if (text.Length == 0) return new ActResult(false, "Empty notice.");
        if (!Plugin.Instance.Configuration.NotifyInChat) return new ActResult(true, "Chat Notices is off in Settings, so nothing was printed.");
        Alerts.Print(text, card.Option, card.Flag);
        return new ActResult(true, text);
    }

    // The prompt has the button that opens it.
    private static ActResult OfferLink(Card card, World world)
    {
        if (!Links.Ask(card, world, DateTime.UtcNow, out var said)) return new ActResult(false, said);
        Plugin.Instance.OpenAsk();
        return new ActResult(true, said);
    }

    private static ActResult Show(string text, Action<string> show)
    {
        if (text.Length == 0) return new ActResult(false, "Nothing to show.");
        show(text);
        return new ActResult(true, text);
    }

    // Also on every check while its flow is on.
    public static ActResult CountDoor(Card card, World world)
    {
        VenueBook.Door.See(DoorCount.At(world, card), world.Now);
        return new ActResult(true, $"{VenueBook.Door.Inside} here now, {VenueBook.Door.Came} so far");
    }

    private static ActResult StepSong(Card card)
    {
        var cfg = Plugin.Instance.Configuration;
        var songs = cfg.Venue.Songs;
        if (songs.Songs.Count == 0) return new ActResult(false, "Your set list is empty. Add songs in the Venue window.");
        if (songs.Step(card.Option, DateTime.UtcNow)) cfg.Save();
        return new ActResult(true, songs.Say(DateTime.Now));
    }

    private static ActResult SetTimer(Card card, World world)
    {
        var cfg = Plugin.Instance.Configuration;
        var name = Timers.Name(Tokens.Fill(card.Value ?? string.Empty, world));
        if (card.Option == Timers.Stop)
        {
            if (Timers.End(cfg.Timers, name)) cfg.Save();
            return new ActResult(true, $"{name} stopped");
        }
        if (!Timers.Start(cfg.Timers, name, Timers.Length(card), DateTime.UtcNow, card.Flag)) return new ActResult(false, $"{Timers.Most} timers are running already.");
        cfg.Save();
        return new ActResult(true, $"{name}, {Timing.SayMs(Timers.Length(card))}");
    }

    private static ActResult Flash(World world)
    {
        Alerts.Flash();
        return new ActResult(true, world.Has("Background") ? "Flashed the taskbar" : "The game is in front, so there was nothing to flash");
    }

    private static ActResult Leave(Card card, string command, bool confirmed)
    {
        if (card.Flag && !confirmed) return new ActResult(true, "Waiting for a yes", NeedsConfirm: true);
        return Cmd(command);
    }

    private static ActResult Collection(Card card)
    {
        var name = card.Value.Trim();
        if (Bridges.PluginSets() is { } all && !all.Any(c => c.Name == name))
            return new ActResult(false, $"There is no plugin collection called {name}. Capitals count.");
        var before = Bridges.CollectionWas(name);
        if (Bridges.CollectionOn(name) == card.Flag) return new ActResult(true, $"{name} was already {(card.Flag ? "on" : "off")}", Engine.SlotKey(card), Switch(before, "saved", name));
        var ok = Bridges.SetCollection(name, card.Flag, out var error);
        if (!ok) return new ActResult(false, error);
        return before is null
            ? new ActResult(true, card.Label + ". Whether it was on before could not be read, so it is not put back")
            : new ActResult(true, card.Label, Engine.SlotKey(card), Switch(before, "saved", name), Look: () => StillOther(name, card.Flag));
    }

    private static ActResult PluginSet(Card card)
    {
        if (Bridges.FindPlugin(card.Value) is not { } plugin) return new ActResult(false, $"{card.Value.Trim()} isn't installed.");
        var (name, want, how) = (plugin.InternalName, card.Flag, card.Permanent ? "saved" : "temp");
        var before = Bridges.PluginOn(name);
        var original = Switch(before, how, name);
        if (before == want) return new ActResult(true, $"{plugin.Name} was already {(want ? "on" : "off")}", Engine.SlotKey(card), original);
        var ok = Bridges.SetPlugin(name, want, !card.Permanent, out var error);
        return ok ? new ActResult(true, card.Label, Engine.SlotKey(card), original, Look: () => StillWrong(name, want)) : new ActResult(false, error);
    }

    private static string Switch(bool? on, string how, string name) => $"{(on == true ? "on" : "off")}|{how}|{name}";

    // Dalamud takes a moment, and another plugin can stand in the way.
    private static string? StillWrong(string name, bool want) =>
        Bridges.FindPlugin(name) is { } now && now.Loaded != want ? $"{name} is still {(want ? "off" : "on")}. Something refused or blocked it." : null;

    private static string? StillOther(string collection, bool want) =>
        Bridges.CollectionNow(collection) is { } now && now != want ? $"The collection {collection} is still {(want ? "off" : "on")}. Something refused or blocked it." : null;

    // What to look at a few seconds after something was put back, or null when there is nothing to check.
    public static Func<string?>? LookBack(string key, string original) =>
        key == GearSets.Slot && GearSets.Find(original, Wardrobe.Sets()) is { } set ? () => Wardrobe.StillWearing(set.Number)
        : key == HudLayouts.Slot && int.TryParse(original, out var layout) ? () => Wardrobe.StillShowing(layout)
        : original.Split('|', 3) is not { Length: 3 } bits ? null
        : key.StartsWith("plugin:", StringComparison.Ordinal) ? () => StillWrong(bits[2], bits[0] == "on")
        : key.StartsWith("collection:", StringComparison.Ordinal) ? () => StillOther(bits[2], bits[0] == "on") : null;

    private static ActResult Glamour(Card card)
    {
        var ok = Bridges.ApplyGlamour(card.Value, out var error);
        return new ActResult(ok, ok ? card.Label : error, ok ? "glamour" : null, "revert");
    }

    private static ActResult GlamourRevert()
    {
        var ok = Bridges.RevertGlamour(out var error);
        return new ActResult(ok, ok ? "Glamour revert" : error, ok ? "glamour" : null, "revert");
    }

    private static ActResult SetStatus(Card card, World world)
    {
        var want = (card.Value ?? string.Empty).Trim().ToLowerInvariant();
        var current = world.OnlineStatus;
        var before = ChatSender.StatusToken(current);
        string? cmd = want == "online" ? ChatSender.StatusOff(current) : ChatSender.StatusCommand(want);
        if (cmd is null && want != "online") return new ActResult(false, $"No command for status {card.Value}.");

        if (cmd is not null && !ChatSender.TrySend(cmd, out var error)) return new ActResult(false, error);
        if (before.Length == 0)
            return new ActResult(true, $"{cmd ?? "online"} (the old status {current} has no command, so it will not be put back)");
        return new ActResult(true, cmd ?? "Already online", "status", before);
    }

    private static ActResult Mod(Card card)
    {
        var dir = (card.Option ?? string.Empty).Trim();
        var name = (card.Value ?? string.Empty).Trim();
        if (!Bridges.TryReadMod(dir, name, out var current, out var error))
            return new ActResult(false, error);

        var changes = ModOptions.Parse(card.Extra);
        var target = new ModState
        {
            Enabled = card.Flag,
            Priority = card.Number,
            Inherit = card.Inherit,
            Settings = ModOptions.Merge(current.Settings, changes),
        };

        if (card.Permanent)
        {
            var ok = Bridges.WritePermanent(dir, name, target, changes, out error);
            return new ActResult(ok, ok ? card.Label : error, ok ? "penumbra:" + dir : null, $"perm|{name}|{Bridges.Pack(current)}");
        }

        var done = Bridges.WriteTemporary(dir, name, target, out error);
        return new ActResult(done, done ? card.Label : error, done ? "penumbra:" + dir : null, $"temp|{name}");
    }

    private static ActResult SetOption(Card card)
    {
        var section = string.IsNullOrWhiteSpace(card.Option) ? "System" : card.Option.Trim();
        var name = (card.Value ?? string.Empty).Trim();
        var written = (card.Extra ?? string.Empty).Trim();
        var slot = $"setting:{section}:{name}";
        // Halfway through a fade, what was there before is where that fade was going.
        var going = Fader.Heading(slot);
        Fader.Stop(slot);
        // The first step also shows whether the game takes it.
        var fades = Fades.Can(name) && card.WaitMs > 0;
        if (!WriteSetting(section, name, fades ? ReadOption(section, name) : written, out var previous, out var error))
            return new ActResult(false, error);
        if (going is not null) previous = going;
        if (fades && Fader.Start(slot, ReadOption(section, name), written, card.WaitMs, v => WriteSetting(section, name, v, out _, out _)))
            return new ActResult(true, $"{name} to {written} over {Timing.SayMs(card.WaitMs)}", slot, previous) { Set = written };
        var detail = $"{name}={written}";
        if (Resolution(name)) detail += " (config only; the live window was not resized by Starflow)";
        return new ActResult(true, detail, slot, previous);
    }

    public static bool Resolution(string name) => name is "ScreenWidth" or "ScreenHeight" or "FullScreenWidth" or "FullScreenHeight" or "ScreenMode";

    public static bool RealOption(string section, string name) =>
        !OptionGuide.Blocked(name) && (section.Equals("Ui", StringComparison.OrdinalIgnoreCase)
            ? Enum.TryParse<UiConfigOption>(name, true, out _)
            : Enum.TryParse<SystemConfigOption>(name, true, out _));

    // Every option a person might set. Game bookkeeping (session ids, login records, device ids) is left out entirely.
    public static string[] OptionNames(string section) =>
        Array.FindAll(section.Equals("Ui", StringComparison.OrdinalIgnoreCase) ? Enum.GetNames<UiConfigOption>() : Enum.GetNames<SystemConfigOption>(), n => !OptionGuide.Blocked(n));

    public static string ReadOption(string section, string name)
    {
        if (section.Equals("Ui", StringComparison.OrdinalIgnoreCase))
            return Enum.TryParse<UiConfigOption>(name, true, out var ui) ? ReadUi(ui) : string.Empty;
        return Enum.TryParse<SystemConfigOption>(name, true, out var sys) ? ReadSystem(sys) : string.Empty;
    }

    public enum Access
    {
        Writable = 0,
        ReadOnly = 1,
        Unreadable = 2,
    }

    // Writes the value that is already there and reads it back. Nothing changes if the write takes,
    // so this tells a writable option from one the game reads but will not let a plugin set.
    public static Access Probe(string section, string name, out string detail)
    {
        var before = ReadOption(section, name);
        if (before.Length == 0)
        {
            detail = "Not readable as a number, so Starflow leaves it alone.";
            return Access.Unreadable;
        }
        try
        {
            // One option only. WriteSetting would also copy the value onto a _DX11 twin that may differ.
            var isFloat = before.Contains('.');
            float.TryParse(before, NumberStyles.Float, CultureInfo.InvariantCulture, out var floating);
            var number = (uint)Math.Max(0, Math.Round(floating));
            if (section.Equals("Ui", StringComparison.OrdinalIgnoreCase) && Enum.TryParse<UiConfigOption>(name, true, out var ui))
            {
                if (isFloat) Plugin.GameConfig.Set(ui, floating);
                else Plugin.GameConfig.Set(ui, number);
            }
            else if (Enum.TryParse<SystemConfigOption>(name, true, out var sys))
            {
                if (isFloat) Plugin.GameConfig.Set(sys, floating);
                else Plugin.GameConfig.Set(sys, number);
            }
        }
        catch (Exception ex)
        {
            detail = "The game refused the write: " + ex.Message;
            return Access.ReadOnly;
        }
        var after = ReadOption(section, name);
        detail = after == before ? $"Writable. Value {before}." : $"Wrote {before}, read back {after}.";
        return after == before ? Access.Writable : Access.ReadOnly;
    }

    // Every System and Ui option. Writes go back with the same value. The report lands in the plugin's config folder.
    public static string ProbeAll()
    {
        var lines = new System.Collections.Generic.List<string>();
        var counts = new int[3];
        foreach (var section in new[] { "System", "Ui" })
        {
            foreach (var name in OptionNames(section))
            {
                var access = Probe(section, name, out var detail);
                counts[(int)access]++;
                lines.Add($"{section}\t{name}\t{access}\t{detail}");
            }
        }
        var path = System.IO.Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "option-report.tsv");
        System.IO.File.WriteAllLines(path, lines);
        return $"{counts[0]} writable, {counts[1]} read only, {counts[2]} not numeric. Report: {path}";
    }

    private static bool WriteSetting(string section, string name, string raw, out string previous, out string error)
    {
        previous = string.Empty;
        error = string.Empty;
        if (OptionGuide.Blocked(name))
        {
            error = $"{name} is game bookkeeping, not a setting, so Starflow leaves it alone.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "No option name.";
            return false;
        }
        var isFloat = raw.Contains('.') || raw.Contains(',');
        if (!float.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var floating))
        {
            error = $"{raw} is not a number.";
            return false;
        }
        var number = (uint)Math.Max(0, Math.Round(floating));

        if (section.Equals("Ui", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<UiConfigOption>(name, true, out var option))
            {
                error = $"{name} is not a real UI option.";
                return false;
            }
            previous = ReadUi(option);
            if (isFloat || previous.Contains('.')) Plugin.GameConfig.Set(option, floating);
            else Plugin.GameConfig.Set(option, number);
            return true;
        }

        if (!Enum.TryParse<SystemConfigOption>(name, true, out var sys))
        {
            error = $"{name} is not a real system option.";
            return false;
        }
        previous = ReadSystem(sys);
        isFloat |= previous.Contains('.');
        if (isFloat) Plugin.GameConfig.Set(sys, floating);
        else Plugin.GameConfig.Set(sys, number);
        WriteTwin(sys, number, floating, isFloat);
        return true;
    }

    private static string ReadSystem(SystemConfigOption option)
    {
        if (Plugin.GameConfig.TryGet(option, out uint u)) return u.ToString(CultureInfo.InvariantCulture);
        if (Plugin.GameConfig.TryGet(option, out float f)) return f.ToString(CultureInfo.InvariantCulture);
        return string.Empty;
    }

    private static string ReadUi(UiConfigOption option)
    {
        if (Plugin.GameConfig.TryGet(option, out uint u)) return u.ToString(CultureInfo.InvariantCulture);
        if (Plugin.GameConfig.TryGet(option, out float f)) return f.ToString(CultureInfo.InvariantCulture);
        return string.Empty;
    }

    private static void WriteTwin(SystemConfigOption option, uint number, float floating, bool isFloat)
    {
        var otherName = option.ToString().EndsWith("_DX11", StringComparison.Ordinal)
            ? null
            : option.ToString() + "_DX11";
        if (otherName is null) return;
        if (!Enum.TryParse<SystemConfigOption>(otherName, out var other) || other.Equals(option)) return;
        try
        {
            if (isFloat) Plugin.GameConfig.Set(other, floating);
            else Plugin.GameConfig.Set(other, number);
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Config twin failed: {Option}", otherName);
        }
    }
}
