using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// A card in plain words, ready to use. When phrases read on from "when", Do phrases are something to do.
public sealed record Phrase(bool When, string Topic, string Say, string Words, string Type, string Value = "", string Option = "", string Extra = "", double Number = 0, Action<Card>? More = null)
{
    public Card Make(Section section) => Fill(Catalog.Make(section, Type));

    // Sets the card up like the example. Its place, note, and on or off stay as they are.
    public Card Fill(Card card)
    {
        (card.Value, card.Option, card.Extra, card.Number) = (Value, Option, Extra, (int)Number);
        (card.WaitMs, card.Repeat, card.Not, card.Flag, card.Detail, card.ListId, card.All) = (0, 1, false, true, string.Empty, string.Empty, false);
        card.More.Clear();
        More?.Invoke(card);
        return card;
    }
}

// Used three ways: the search in + Add, Build It With Me, and the examples on each card. No Dalamud types, so it can be tested.
public static class Phrases
{
    private static Phrase W(string topic, string say, string words, string type, string value = "", string option = "", string extra = "", double number = 0, Action<Card>? more = null) =>
        new(true, topic, say, words, type, value, option, extra, number, more);

    private static Phrase D(string topic, string say, string words, string type, string value = "", string option = "", string extra = "", double number = 0, Action<Card>? more = null) =>
        new(false, topic, say, words, type, value, option, extra, number, more);

    private static Phrase Volume(string say, string words, string name, string to) => D("Sound and Display", say, "volume audio " + words, CardType.Setting, name, "System", to);

    public static readonly IReadOnlyList<Phrase> All =
    [
        W("Where You Are", "I'm in a town", "city enter arrive go", CardType.Place, "Town"),
        W("Where You Are", "I'm in a housing area", "house home ward district enter", CardType.Place, "Housing"),
        W("Where You Are", "I'm in an inn room", "enter", CardType.Place, "Inn"),
        W("Where You Are", "I'm in a duty", "dungeon raid trial instance enter", CardType.Duty, "in"),
        W("Where You Are", "I change zone", "area map travel teleport arrive enter new", CardType.Arrived, "", "zone", number: 6),
        W("Where You Are", "I visit another world", "travel server arrive change", CardType.Arrived, "", "world", number: 10),
        W("Where You Are", "it rains", "weather raining rainy storm wet", CardType.Weather, "Rain|Showers|Thunderstorms"),
        W("What You're Doing", "I log in", "login start play character", CardType.Arrived, "", "login", number: 20),
        W("What You're Doing", "I'm in combat", "fight fighting battle enter start", CardType.State, "InCombat"),
        W("What You're Doing", "I'm not in combat", "out of leave end fight fighting battle", CardType.State, "InCombat", more: c => c.Not = true),
        W("What You're Doing", "I'm on a mount", "mounted riding ride", CardType.State, "Mounted"),
        W("What You're Doing", "I'm crafting", "craft crafter synthesis", CardType.State, "Crafting"),
        W("What You're Doing", "I'm gathering", "gather mining botany gatherer", CardType.State, "Gathering"),
        W("What You're Doing", "I'm fishing", "fish fisher cast", CardType.State, "Fishing"),
        W("What You're Doing", "I'm playing bard music", "perform performing performance instrument song", CardType.State, "Performing"),
        W("What You're Doing", "I'm in GPose", "group pose photo picture camera screenshot", CardType.State, "GPose"),
        W("What You're Doing", "a cutscene plays", "scene story watching", CardType.State, "Cutscene"),
        W("What You're Doing", "I'm in another window", "alt tab tabbed background away behind", CardType.State, "Background"),
        W("What You're Doing", "I'm on a tank, healer, or DPS job", "combat class role switch", CardType.Role, "Tank|Healer|DPS"),
        W("What You're Doing", "I'm set to Busy", "do not disturb status", CardType.Status, "Busy"),
        W("What You're Doing", "I'm set to Away", "afk status", CardType.Status, "away"),
        W("What You're Doing", "I'm set to Role-playing", "roleplaying roleplay rp status", CardType.Status, "rp"),
        W("Venues and Music", "my venue is open", "opening hours schedule club bar", CardType.Opening, "", OpenHours.Open, number: OpenHours.SoonUsual),
        W("Venues and Music", "someone new comes close", "greet welcome guest visitor hello arrive walk up", CardType.GreetOnce, "", "any|anyone", number: Greets.RangeUsual),
        W("Venues and Music", "one of my regulars is close", "friend known guest near nearby", CardType.NearPlayer, ">=1", "any|regulars", number: 20),
        W("Venues and Music", "my set list moves on", "song change next bard music", CardType.SongChange, number: 5),
        W("People", "someone sends me a tell", "dm message whisper private pm receive get", CardType.Tell, number: 5),
        W("People", "I missed tells while away", "dm message whisper private back return", CardType.MissedTells, ">=1"),
        W("People", "someone invites me to a party", "invited invite invitation group", CardType.Invited, "", "party", number: 15),
        W("People", "a ready check starts", "readycheck raid", CardType.Invited, "", "ready", number: 15),
        W("People", "a friend logs in", "online comes on login", CardType.Friend, "", "on", number: 10),
        W("People", "someone uses an emote on me", "wave hug dance at", CardType.Emote, "any", "on-me", number: 5),
        W("People", "someone raises me", "raised revive resurrect cast spell ability on me", CardType.Ability, "=Raise | =Resurrection | =Ascend | =Egeiro | =Verraise | =Angel Whisper", "on-me", number: 10),
        W("People", "I use an ability", "cast spell action skill", CardType.Ability, "", "by-me", number: 5),
        W("People", "someone sends me a link", "tell url youtube spotify song website", CardType.Tell, Links.InText, number: 5),
        W("People", "someone targets me", "targeted targeting looks looking at", CardType.State, "Targeted"),
        W("People", "I'm in a party", "group join joined together", CardType.State, "InParty"),
        W("People", "my party is full", "group eight members", CardType.Party, ">=8"),
        W("People", "a friend is close by", "near nearby around", CardType.NearPlayer, ">=1", "any|friends", number: 30),
        W("People", "it's crowded around me", "crowd busy people many venue near", CardType.Nearby, ">=10", "tight", number: 5),
        W("Duties", "my duty is ready", "queue pop pops finder", CardType.DutyMoment, "", "pop", number: 20),
        W("Duties", "I finish a duty", "complete completed clear cleared done end", CardType.DutyMoment, "", "completed", number: 10),
        W("Duties", "someone in my party goes down", "dies die dead death ko member", CardType.PartyDown, ">=1"),
        W("Duties", "my HP is low", "health hurt life", CardType.Vitals, "<30%", "hp", "me"),
        W("Time and Things", "it's evening", "time night clock hour", CardType.Time, "18:00-23:00"),
        W("Time and Things", "it's night in Eorzea", "time clock et dark", CardType.Time, "et 18:00-06:00"),
        W("Time and Things", "it's the weekend", "saturday sunday day", CardType.Weekday, "sat,sun"),
        W("Time and Things", "an hour goes by", "every hourly often timer repeat", CardType.Every, number: 5, more: c => c.WaitMs = 3_600_000),
        W("Time and Things", "a timer runs out", "done ends countdown", CardType.Timer, number: 6),
        W("Time and Things", "the daily reset is close", "day roulette soon", CardType.GameTime, "daily", "soon", number: 30),
        W("Time and Things", "my bags are almost full", "inventory space slots", CardType.Bags, "<=5", "free"),
        W("Time and Things", "my gear needs a repair", "durability worn broken mender", CardType.Gear, "<=20", "durability"),
        W("Time and Things", "my food runs out", "well fed meal buff ends", CardType.Effect, "Well Fed", number: 300),
        W("Time and Things", "my retainers are back", "venture ventures retainer done", CardType.Dailies, ">=1", "retainers"),

        D("Venues and Music", "count my visitors", "venue guests door how many people", CardType.DoorCount, number: DoorCount.RangeUsual),
        D("Venues and Music", "go to the next song", "set list bard music", CardType.SongStep, "", SetList.Next),
        D("Venues and Music", "walk instead of run", "slow walking", CardType.Walk),
        D("Venues and Music", "play a song with Orchestrion", "music bgm soundtrack", CardType.PluginControl, "", "orchestrion-song"),
        D("Tell You", "show a pop-up", "popup toast message notify notification remind text", CardType.Toast, "Something happened", "corner"),
        D("Tell You", "put a banner across the screen", "big text message show large", CardType.Banner, "Heads up", "gold", number: 4),
        D("Tell You", "play a sound", "noise ping ding chime alert", CardType.Sound, number: 3),
        D("Tell You", "flash the taskbar", "blink window alert", CardType.Flash),
        D("Tell You", "say something out loud", "speak voice read talk", CardType.Speak, "Something happened"),
        D("Tell You", "write a line in my chat", "notice print text log message", CardType.Notice, "Something happened"),
        D("Tell You", "note it in my journal", "write diary log keep", CardType.Journal, "{zone} as {job}", "Notes"),
        D("Tell You", "start a ten minute timer", "countdown minutes clock", CardType.TimerSet, "Timer", more: c => c.WaitMs = 600_000),
        Volume("turn the music down", "bgm lower quieter soften reduce", "SoundBgm", "20"),
        Volume("turn the music off", "bgm mute silence stop no", "SoundBgm", "0"),
        Volume("turn all sound down", "master lower quieter reduce game", "SoundMaster", "20"),
        Volume("turn bard music off", "perform performance mute silence stop bards", "SoundPerform", "0"),
        D("Sound and Display", "hide other players' battle effects", "vfx spell flashy reduce turn off", CardType.Setting, "BattleEffectOther", "Ui", "2"),
        D("Sound and Display", "switch to my second HUD layout", "interface change ui", CardType.HudLayout, number: 2),
        D("Your Status", "set me to Busy", "do not disturb online status", CardType.Online, "busy"),
        D("Your Status", "set me to Away", "afk online status", CardType.Online, "away"),
        D("Your Status", "set me to Role-playing", "roleplaying roleplay rp online status", CardType.Online, "rp"),
        D("Your Status", "set me to Looking for Party", "lfp lfg online status group", CardType.Online, "lfp"),
        D("Your Status", "change my search comment", "info set write text", CardType.SearchComment, "In {zone} on {world}", more: c => c.Back = true),
        D("Your Status", "put a title over my name", "honorific nameplate custom", CardType.Title, "On a Break", "own", "FFD27F|7A3E00"),
        D("Your Look", "put on a Glamourer design", "outfit clothes glam wear change dress", CardType.Glamour),
        D("Your Look", "hide my hat", "head helmet helm gear show", CardType.GlamourShow, "", "hat", more: c => c.Flag = false),
        D("Your Look", "change my gear set", "job class switch equip", CardType.GearSet),
        D("Your Look", "bring out a random minion", "pet summon call", CardType.Minion, "", "random"),
        D("Your Look", "put on a Moodle", "status icon buff", CardType.Moodle),
        D("Plugins and Travel", "turn a plugin on", "enable start off disable", CardType.PluginSet),
        D("Plugins and Travel", "stop YesAlready for a while", "pause auto yes confirm turn off", CardType.PluginControl, "", "yesalready-pause", number: 60),
        D("Plugins and Travel", "turn a plugin collection on", "enable group profile off disable", CardType.Collection),
        D("Plugins and Travel", "take me home", "teleport travel go house lifestream return", CardType.Lifestream, "home"),
        D("Plugins and Travel", "run a command", "slash macro type use", CardType.Command, "/sit"),
        D("Plugins and Travel", "offer to open the link", "url browser website youtube spotify song tell", CardType.OpenLink, "", "tell"),
        D("Plugins and Travel", "ask me first", "question choose pick buttons confirm yes", CardType.Ask, "Shall I go on?", more: c => c.WaitMs = 60_000),
    ];

    // Words that say nothing about which card is meant.
    private static readonly HashSet<string> Filler = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "i", "i'm", "im", "am", "my", "me", "when", "whenever", "if", "is", "it", "it's", "its", "to", "of", "in", "into", "on", "at", "and", "then", "do", "please", "want", "make", "that", "get",
    };

    public static IEnumerable<Phrase> For(bool when) => All.Where(p => p.When == when);

    public static List<Phrase> For(Card card) => [.. All.Where(p => p.Type == card.Type && p.When == CardType.IsCondition(card.Type))];

    // Every word that means something has to fit, by its beginning, so "raining" finds "rain" and the other way around. The closest come first.
    public static List<Phrase> Search(bool when, string? text)
    {
        var words = Split(text).Where(w => !Filler.Contains(w)).ToList();
        if (words.Count == 0) return [];
        var hits = new List<(int Rank, Phrase Phrase)>();
        foreach (var phrase in For(when))
        {
            var said = Split(phrase.Say);
            var more = Split(phrase.Words);
            var rank = 0;
            foreach (var word in words)
            {
                if (said.Exists(s => Fits(s, word))) continue;
                if (!more.Exists(s => Fits(s, word))) { rank = -1; break; }
                rank++;
            }
            if (rank >= 0) hits.Add((rank, phrase));
        }
        return [.. hits.OrderBy(h => h.Rank).Select(h => h.Phrase)];
    }

    private static List<string> Split(string? text) => [.. (text ?? string.Empty).Split([' ', ',', '.', '!', '?', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static bool Fits(string one, string two)
    {
        var (longer, shorter) = one.Length >= two.Length ? (one, two) : (two, one);
        // A short word has to be typed as it is, or as the start of what it will become.
        return shorter.Length >= 3 ? longer.StartsWith(shorter, StringComparison.OrdinalIgnoreCase) && (one.Length >= two.Length || longer.Length - shorter.Length <= 3)
            : one.StartsWith(two, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Build It With Me ----------

    // A flow from a when and one or more things to do. It comes out switched off.
    public static FlowItem Build(Phrase when, IReadOnlyList<Phrase> todo, bool putBack, string? name = null)
    {
        var flow = new FlowItem
        {
            Name = string.IsNullOrWhiteSpace(name) ? NameFor(when, todo) : name.Trim(),
            Enabled = false,
            OnStop = putBack ? StopMode.Revert : StopMode.Keep,
        };
        flow.Cards.Add(when.Make(Section.When));
        foreach (var phrase in todo) flow.Cards.Add(phrase.Make(Section.Do));
        return flow;
    }

    public static string NameFor(Phrase when, IReadOnlyList<Phrase> todo) =>
        todo.Count == 0 ? string.Empty : Titled($"{todo[0].Say}{(todo.Count > 1 ? " and more" : string.Empty)} when {when.Say}");

    private static readonly HashSet<string> Small = new(StringComparer.OrdinalIgnoreCase) { "a", "an", "the", "of", "in", "and", "to", "on", "at", "or", "by", "for", "with" };

    public static string Titled(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
            if (i == 0 || !Small.Contains(words[i])) words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
        return string.Join(' ', words);
    }

    // ---------- the short list ----------

    // What + Add shows in Simple. Everything else is one click or a search away.
    public static readonly IReadOnlySet<string> Common = new HashSet<string>(StringComparer.Ordinal)
    {
        CardType.State, CardType.Place, CardType.Zone, CardType.Duty, CardType.DutyMoment, CardType.Arrived, CardType.Tell, CardType.Friend, CardType.Emote, CardType.Time,
        CardType.Weekday, CardType.Weather, CardType.Job, CardType.Role, CardType.Status, CardType.Group, CardType.Vitals, CardType.Housing, CardType.Timer,
        CardType.Toast, CardType.Banner, CardType.Sound, CardType.Notice, CardType.Command, CardType.Wait, CardType.Setting, CardType.Online, CardType.SearchComment, CardType.Glamour,
        CardType.GearSet, CardType.HudLayout, CardType.PluginSet, CardType.Collection, CardType.Lifestream, CardType.TimerSet,
    };
}
