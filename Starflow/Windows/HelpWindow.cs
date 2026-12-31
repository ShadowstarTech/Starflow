using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Starflow.Windows;

public sealed class HelpWindow : Window
{
    private readonly Plugin plugin;
    private string optionFilter = string.Empty;
    private int optionSection;
    private string? openTab;

    // Opens the window on one tab: "options", "reactions", "tokens", "controlling".
    public void Show(string tab)
    {
        openTab = tab;
        IsOpen = true;
    }

    private bool Tab(string label, string key)
    {
        var flags = openTab == key ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        var open = ImGui.BeginTabItem(label, flags);
        if (open && openTab == key) openTab = null;
        return open;
    }

    public HelpWindow(Plugin plugin) : base("Starflow Help###FlowHelp")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(460, 360),
            MaximumSize = new Vector2(1200, 1400),
        };
    }

    public override void Draw()
    {
        if (!ImGui.BeginTabBar("help")) return;
        if (ImGui.BeginTabItem("Basics"))
        {
            Para("A flow is four sections, read top to bottom.");
            Bullet("When", "Conditions. All of them, or any of them. Right-click a card and pick Set to Not to match when it is false. The dot fills when that card is true right now.");
            Bullet("Do", "Runs once, in order, when When becomes true.");
            Bullet("Until", "Optional. Ends the flow early while When is still true. After that it waits for When to go false once before it can start again. Leave it empty and the flow simply ends when When goes false.");
            Bullet("After", "Runs once, in order, when the flow ends for any reason.");
            Para("Revert puts things back the way they were before the flow started, once After is done: game settings, online status, looks, Penumbra mods, Moodles, titles, minions, mounts, fashion accessories, and plugins or collections turned on or off. Something that was already on stays on. Keep leaves everything as it is.");
            Para("Commands and Party Finder text are not put back, so add a card to After for those. Search Comment, Penumbra Collection, and Moodle presets have a tick for it: Put Back When the Flow Stops. It is on for new cards, and off on ones from before 0.0.4.6.");
            Para("If you log out or the game closes while a flow is on, what it changed goes back a few seconds after your next login. Anything you changed yourself in the meantime stays.");
            Para("New here? Templates, then Get Started, brings in a few shared flows for what you care about. They come in off. Build It With Me, next to it, asks what should happen and when, and makes the flow.");
            Para("Search in + Add takes plain words, such as when it rains or turn the music down. Each card has examples you can click. Simple View, in Settings, shows only the most used cards and options.");
            Para("Try It, on an open flow, runs it for a minute as if When were true, then puts everything back. To test one condition, right-click a When card and pick Pretend It's True for a Minute.");
            Para("The On tick switches a flow on or off. With it on, Auto starts by itself, and Prompt puts the flow in Prompts and waits for a yes.");
            Para("With no character in, at the title screen or character select, only flows with a Logged Out, Title Screen, Character Select, or Character Creation state run. Plugin, game setting, banner, sound, speech, and webhook cards work there. The rest need a character and are skipped.");
            Para("Undo and Redo at the top step back and forward through your last 50 changes, such as a card you deleted by accident. They last until the game closes, and leave the On tick alone. Deleted flows and daily backups are under Activity.");
            Para("Right-click a card to Copy, Duplicate, or move it: between When and Until, or between Do and After. After a Copy, + Paste shows next to + Add, in any flow.");
            Para("Drag a card to move it, within its section or to the one it can share. Right-click a flow or folder in the list for more, such as ticking on a whole folder.");
            Para("Switch a Flow, a Do card, turns another flow or a whole folder on or off, such as Raid Night. Flow State, a When card, is true while another flow is running or switched on.");
            Para("In Settings, under On Screen, you can show the flows that are on in the server info bar, and Quick Buttons: a small bar to switch or run flows. Right-click a flow or folder to put it there. Right-click the bar to add text, such as {zone} or another plugin's status, or a button that runs a command.");
            Para("{who} is the player who set off the flow: who went down, targeted you, sent the tell, or used the emote. It stays the same until the flow starts again. To act on them, add a Player Action and pick Whoever Set Off This Flow. To keep the name for other flows, put {who} in a Set Value card.");
            Para("Random Pick: click All of These next to Do to run one of its cards at random each time instead. A card can also join a pick by itself and come up more or less often.");
            Para("Pick One at Random, on a card: give one card several texts, commands, emotes, sounds, titles, designs, or Moodles, and it uses one of them each time. With three or more, it won't use the same one twice in a row.");
            Para("How Many Times, a When card, counts how often the other cards came true, such as 3 times in 10 minutes, then starts the flow and counts again. In Order wants the cards above it first and the ones below after, within the time you set. Something that is already true when you switch the flow on doesn't count.");
            Para("Or, a When and Until card, splits the list: the cards above it, or the ones below. Every So Often comes true for a moment again and again while the other cards are true, such as every hour.");
            Para("Wait Until, a Do and After card, holds the cards after it until something is true, such as Not In Combat. When its time runs out it goes on, or skips the rest if you pick that.");
            Para("Only If, a Do and After card, looks at something once, when the list gets there. The cards below it run if it is true, down to an Otherwise, an Either Way, or the next Only If. It can look at a state, or at a value such as {job}, {hp}, or {v:name}.");
            Para("Ask a Question shows buttons in Prompts and holds the list until you pick. {answer} is what you picked, for an Only If or any text. Do Again starts Do over from the top, until the flow stops or as many times as you set.");
            Para("Timers have a name. Start a Timer counts down, Timer in When comes true when it runs out, and {t:name} is the time left. Right-click one on screen to stop or hide it.");
            Para("Paste a Game Macro, in + Add under Do or After, turns the lines you copied into cards. Checkup, under Activity, lists what is missing or in the way in the flows that are on.");
            Para("Dailies and Retainers, a When card, reads the counters the game keeps. The game only sends your retainers' times when you open a summoning bell, so Starflow remembers them for each character.");
            Para("Write in Journal keeps dated lines on pages of your own, under Activity, Journal. They are on this PC only, and Publish and Share leave them out.");
            Para("Add text after a bar for when there is nothing to fill in, such as {target|nobody}.");
            Para("Chance, a When card, is true some of the time. It rolls once each time the other cards come true. A Wait can take a random length between two times.");
            Para("Hold to Start: When must stay true this long before Do runs. Hold to Stop: When must stay false this long before the flow stops, so a short change does nothing. Cooldown leaves time between one start and the next.");
            Para("A Wait card only delays the next card. When and Until are checked the whole time. If the flow stops during a Wait in Do, the rest of Do is dropped. If When comes true again during a Wait in After, the rest of After is dropped and nothing is put back.");
            Para("Changes save on their own. The sign at the top says Saved once the file has been written and checked. Not Saved means Starflow is still trying; hover it for the reason, or click it to try right away.");
            Para("Dry run lists each stage, Do, After, and Revert, with timings. Why says in one line why a flow is on or off, then shows every condition.");
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Matching"))
        {
            Bullet("Lists", "One card can hold many zones, duties, worlds, jobs, roles, weathers, emotes, effects, states, windows, or players. Tick them, add a whole region with Add All, or use Paste a List. A ticked zone matches its whole name, so Mist is only Mist.");
            Bullet("Players", "Cards that ask who, such as Tell, Target, and Nearby Player, list the people around you, your party, and recent names. Use + Add Name for anyone else. A ticked player matches the whole name. On cards about who sent, invited, or changed something, a typed name has to be the whole name too.");
            Bullet("Saved Lists", "Save as List gives a list a name, such as Cozy Zones, so other cards of that kind can use it. A change on one card reaches the others. A flow you share takes the values with it, not the list.");
            Bullet("Any or All", "A list is true when any one of them is. Blank means anyone on the player cards, but a saved list you empty means nobody. States, effects, and windows can also ask for all of them at once. For none of them, set the card to Not.");
            ImGui.Separator();
            Para("Typed text matches in two ways. On cards with a list, it's under Type It Instead.");
            Bullet("Words", "Split on |. Any word that appears in the value matches, without case. Limsa | Gridania matches either city.");
            Bullet("Regex", "Write /pattern/ or re:pattern. Matched without case. The | inside a pattern is the regex 'or'.");
            ImGui.Separator();
            Para("Regex quick guide:");
            Code("^Lim", "starts with Lim");
            Code("Skies$", "ends with Skies");
            Code("^(Mist|The Goblet)$", "exactly Mist or The Goblet");
            Code("Crystarium|Eulmore", "either one, anywhere in the name");
            Code("^The ", "names that start with 'The '");
            Code("\\d+", "contains a number");
            Code("^(?!Limsa)", "anything that does not start with Limsa");
            Para("A bad pattern shows in red under the field and does not match anything.");
            ImGui.Separator();
            Para("Numbers: pick At Least, At Most, Between, and so on, then the number. In a text box, write >=4, <8, =1, !=2, or a range 1-4.");
            Para("Hours: drag the hour or the minutes, or double-click to type. Hours can run past midnight. Clock Range uses your time or the Eorzea clock.");
            ImGui.EndTabItem();
        }
        if (Tab("Reactions", "reactions"))
        {
            Para("Some When cards read small things from play: HP, MP, GP, and CP; effects on you, your target, or your party; enemies targeting you; damage you just took; party members who are down; and chat messages.");
            Para("Starflow reacts to them by changing setup around you: settings, status, looks, mods, notices, webhooks, travel. It is meant for reacting, not for playing.");
            Ui.Wrapped(Ui.Amber, "A flow that uses any of these cards holds off on actions and macros (/ac, /action, /pvpaction, /blueaction, /petaction, /gaction, /macro) and says why.");
            ImGui.Separator();
            Bullet("HP, MP, GP, CP", "Compare points, or a percent of the maximum. For you, your target, any party member, or every party member.");
            Bullet("Effect", "A buff or debuff by name, a | b, or /regex/. On you, your target, or anyone in the party. It can also wait until one is running out, such as food with five minutes left.");
            Bullet("Enmity", "How many enemies are targeting you right now. Exactly 0 means nothing is.");
            Bullet("Took Damage", "Your HP dropped within the last few seconds. Other players can only hurt you in PvP, so 'from a player' means PvP and 'from an NPC' means everywhere else.");
            Bullet("Party Down", "How many party members are at 0 HP.");
            Bullet("Ability or Spell", "One you use, one a player or enemy uses on you, or one used nearby. It counts when it takes effect. In Do cards, {event1} is the ability and {who} is the other player.");
            Bullet("Chat Message", "Someone said something in the channels you pick, from a sender you name, matching a word or /regex/. It stays true for a few seconds after the message.");
            ImGui.Separator();
            Ui.Wrapped(Ui.Amber, "A chat card lets other people trigger your flows. Anyone who can type in those channels can make your character emote, speak, change looks, or travel through whatever that flow does. Keep the senders and channels narrow, prefer Prompt mode, and only use it with people you trust. How you use it is up to you.");
            Bullet("Links", "Press Has a Link on a Tell or Chat card, then add Open a Link in Do. It shows the address and who sent it, and your browser opens only when you press the button.");
            ImGui.EndTabItem();
        }
        if (Tab("Around You", "around"))
        {
            Para("Nearby Player: someone close by, and what they are doing: playing music, dancing, sitting, targeting you or someone you name, or with or without an effect. Pick who, how close, and how many.");
            Para("Nearby Count: how many people there are in how tight a space, around you, your target, a musician, or a player you name. The Tightest Group finds the most people standing close together, even off to the side.");
            Para("My Spot: stand in your garden, at a door, or on a pier, and press Use Where I'm Standing. Near Something looks for an aetheryte, bell, board, door, NPC, or anything placed in a house or yard, garden beds too. Area is a named part of a zone, and Near Fishing is a fishing hole.");
            Para("People run past, so give these flows a little Hold to Start and Hold to Stop. Ignore Passersby on the card sets both.");
            Para("Player Action does something to one player: your target, whoever targeted you, whoever emoted at you, whoever sent you a tell, or the nearest one. Tells, invites, friend requests, meld requests, and the blacklist ask you first each time.");
            Para("The game has one volume for all bard music. A flow can turn it down when the closest bard is far away, or while one player is playing.");
            Para("Nameplate Line puts your own text above your name, Highlight a Player gives someone a color, icon, or note, and Nameplate Parts hides your title or tag. Only you see these.");
            Para("Glamour Item puts on one item, or only its dyes, in one place. Show or Hide Gear does your hat, visor, weapon, and ears. Both work through Glamourer and go back when the flow stops.");
            Para("Mute a Bard silences one player's music and leaves the rest. It is still being tried out, so it is off until you allow it in Settings. Bards who stand on the same spot can't be told apart.");
            Para("Bags: free slots, how many you have of an item, or gil. Gear: your most worn piece, or pieces ready for materia. Weather can also be coming up, within the minutes you pick.");
            Para("Resets and Events: the daily and weekly resets, levequest allowances, ocean fishing, GATEs, the Fashion Report, the Jumbo Cactpot drawing, and the housing lottery, some minutes before or once they start.");
            Para("Gear Set changes to one of your gear sets, and HUD Layout to one of your four layouts. What you had before comes back when the flow stops. In a fight, gear waits until the fight is over.");
            Para("Minion, Mount, and Fashion Accessory: bring out one, a random one from all of yours or a list, or put it away. The one you had comes back when the flow stops. If you changed mounts or accessories yourself in between, yours stays.");
            Para("Custom Title: a title over your name, with its own color and glow. Starflow draws it for you alone. With Honorific on, the card can set it there instead, and players who sync with you may see it.");
            ImGui.EndTabItem();
        }
        if (Tab("Venues", "venues"))
        {
            Para("For hosts, role play, and bards. The Venue button, or /fl venue, holds your opening hours, door count, regulars, and set list.");
            Bullet("Opening Hours", "Set your days and times once. The card is true while you're open, closed, or some minutes before either. {opening} says it in words, such as Open until 23:00.");
            Bullet("Door Count", "Do: counts who comes near while the flow is on, each player once a night. {visitors}, {mostatonce}, and {inside} are the numbers. No names are kept.");
            Bullet("Regulars", "People you add, with a note of your own. Pick Your Regulars on Nearby Player, Greet Once, or Highlight a Player. {regular} and {regularnote} are the closest one. Right-click a player in the game or in Chat 2, then Starflow, to add them here or to a saved list of players. The list stays on this PC.");
            Bullet("Greet Once", "True for one player at a time, and once a night for each. Set the flow to Prompt, so it asks before you greet. {who} is their name, and {whofirst} their first name.");
            Bullet("Set List", "Add your songs, then press Start the Set. A small box moves to the next song, and so do /fl song next and the Set List card. {song} and {nextsong} go in a title, comment, or toast.");
            Bullet("Scenes", "Templates, New Scene: music, outfit, title, walking, and more in one flow that you switch on and off. In the Scenes folder one is on at a time, and any folder can do that: right-click it and pick One Flow at a Time.");
            Bullet("Walk or Run", "Do: walks instead of running, and goes back when the flow stops.");
            Ui.Wrapped(Ui.Amber, "Greetings that send themselves to everyone read as spam. Keep those flows on Prompt.");
            ImGui.EndTabItem();
        }
        if (Tab("Alerts", "alerts"))
        {
            Para("When Something Happens cards are true for a few seconds after it happens, then false again. Each has its own time on the card.");
            Para("Last 10 Events, at the bottom of the + Add list in When and Until, is live: what really happened in the last few minutes. Click one to add a card that catches the next one like it.");
            Bullet("Tell (DM) Received", "A private message, from anyone or the people you name.");
            Bullet("Missed Tells", "How many tells came in while you were Away or in another window. The count starts over the next time you go away.");
            Ui.Wrapped(Ui.Amber, "While you're set to Busy, the game turns tells away before they reach you, so nothing can count them. The shared flow Still Busy Reminder tells you when you forgot to switch it off.");
            Bullet("Invited or Asked", "Party, alliance, linkshell, friend, trade, duel, or ready check.");
            Bullet("Friend Online", "A friend or Free Company member logs in or out.");
            Bullet("Party Change", "You were made the leader, you joined or left, or someone else did.");
            Bullet("Just Arrived", "You logged in, changed zone, or travelled to another world.");
            Bullet("Commendation", "You received player commendations.");
            Bullet("Duty Moment", "The queue popped, or a duty started, completed, or wiped.");
            Bullet("On-Screen Message", "The game showed a message on screen, such as a quest update or red error text.");
            Bullet("Look Change", "A design went on, you went back to your own look, or your gear set changed.");
            Bullet("Pair Request", "Someone asked to pair in Lightless Sync or PlayerSync.");
            ImGui.Separator();
            Bullet("Toast", "A short message over the game, or a pop-up in the corner.");
            Bullet("Banner", "Big text across the screen for a few seconds. Settings can let it show in GPose and cutscenes too.");
            Bullet("Flash the Taskbar", "For when the game is behind another window.");
            Bullet("Sound", "A chat sound, one of the game's menu sounds, which you can name, or your own .wav, .mp3, or .wma file at the volume you pick. Preview plays it. Share codes leave the file's path out.");
            Bullet("Party Finder Text", "Fills in the comment on your recruitment form, and its duty and other choices if you like. You still open the form and post it yourself. The password is left alone.");
            Bullet("Answer or Refuse", "Accept or decline a party invite, answer a ready check, or refuse duels. It does not start duties, trade, or spend anything.");
            Bullet("Show the Tells I Missed", "In Settings: a small window with the tells that came while you were away. Off unless you turn it on.");
            ImGui.EndTabItem();
        }
        if (Tab("Saved Values", "values"))
        {
            Para("A flow can remember something and use it later, even after you log out or close the game.");
            Bullet("Set Value", "Do: give it a name, then text, a number to add, what a plugin answers, or a plugin's setting. Text can hold tokens, such as {zone} or {pfcomment}.");
            Bullet("{v:name}", "Use the value in any text: commands, notices, toasts, comments, webhooks.");
            Bullet("Saved Value", "When: the value is set, or matches a word, number, or /regex/.");
            Bullet("Keep It Up to Date", "On a Set Value card: the value follows the game while the flow is on, so the last one is still there after you log out.");
            Bullet("Values", "The button, or /fl values, lists what is saved. Change or clear any of them there.");
            Para("Values belong to the character that saved them, unless the card says every character shares them.");
            ImGui.Separator();
            Para("Moodles, through the Moodles plugin:");
            Bullet("Moodle", "Do: put one on, take one off, use a preset, or clear them. Taking off the others in its folder keeps one of a set on.");
            Bullet("Moodle On", "When: a Moodle you have on.");
            Bullet("Temporary Moodle", "Do: design one on the card, with an icon, title, and description. Text such as {zone} stays up to date. It comes off when the flow stops, and yours stay as they are.");
            Bullet("Moodle Change", "When: one went on, came off, is running out, or its stacks changed.");
            Bullet("Moodles Savestate", "Do: pick a set, such as battery levels. While the flow is on, Starflow remembers which one you have, and puts it back after a login, zone change, or world visit.");
            ImGui.EndTabItem();
        }
        if (Tab("Sharing", "sharing"))
        {
            Bullet("Publish", "On any flow: a name, the idea behind it, and Publish. No account needed. Someone looks at it first; once approved it is in Shared Flows for everyone.");
            Bullet("Shared Flows", "Templates, then Shared Flows from GitHub: search or open a heading, pick a flow to see what it does, then Add. It comes in off.");
            Bullet("Copy Code", "One line for a post or message. Import reads it.");
            Bullet("Folders", "Right-click a folder to copy it as one code, or publish it as one listing. Flows that switch each other still find each other.");
            Bullet("Newer Versions", "When a shared flow you added has changed, it says so on the flow. See It shows the new one, and Update Mine puts it in. Starflow looks once after the game starts; you can turn that off in Settings.");
            Para("Only settings go out. Character names, worlds, house addresses, designs, mods, collections, and webhook links are left out, and text you typed stays out unless you tick it. Publish shows you all of it first.");
            ImGui.EndTabItem();
        }
        if (Tab("Plugins", "plugins"))
        {
            Para("Flows can read and drive your other plugins. The Plugins button lists every installed plugin with what it shares, and adds it to the open flow as a card.");
            Bullet("Plugin State", "The plugin is on, off, installed, not installed, out of date, or a testing or dev version.");
            Bullet("Plugin Status", "What a plugin answers when asked: busy, enabled, a count, a name. Works with functions the plugin shares.");
            Bullet("Plugin Setting", "A setting in the plugin's saved settings. It follows the last save, so a change can show a little late.");
            Bullet("Live Value", "What is inside a running plugin right now, for one that shares nothing. Pick it in the Plugins window, under Live Values. Starflow only looks. An update to that plugin can rename a value; the card then counts as false and says so.");
            Bullet("Part", "On Plugin Status and Set Value: one piece of an answer that holds several, such as the first name on a list. Parts... shows what there is.");
            Bullet("Plugin Event", "A plugin announced something in the last few seconds. Each piece of it can be checked on its own, and {event} holds what it said for your Do cards.");
            Bullet("Info Bar Text", "What a plugin writes in the server info bar. Many show their status only there.");
            Bullet("Plugin Window", "A plugin's window is open.");
            Bullet("When It Changes", "On Plugin Status, Plugin Setting, Live Value, and Info Bar Text: true for a few seconds after the answer is a new one, whatever it is.");
            Bullet("Plugin Function", "Do: set or start something in a plugin through a function it shares. When the plugin also shares a way to read the value, the old one is put back on stop.");
            Bullet("Plugin Control", "Do: YesAlready and Pandora's Box switches, a pause for one of their features, a song in Orchestrion, a Customize+ profile, or open a plugin's window.");
            Bullet("Command", "Do: any slash command. This is the way in for a plugin that shares no functions.");
            ImGui.Separator();
            Para("Compare with on, off, >=4, 1-4, =exact, !=this, a word, or /regex/. Blank means on.");
            Para("In text: {live:Plugin/Value} is a live value, {ask:Plugin.Function} is what a function answers, with /Part after it for one piece, and {event1/Part} is one piece of an event that sends JSON. Blank when there is no answer.");
            Para("A plugin that is off or doesn't answer counts as no match, with or without Not. Use Plugin State to react to a plugin being off.");
            ImGui.Separator();
            Bullet("Watch", "A tab in the Plugins window. Press Watch, use the other plugin, and see what it announces. + When turns a line into a card.");
            Bullet("Find a Setting", "Also in the Plugins window. Press Start, change something in the other plugin, press Stop, and Starflow lists the settings that were saved differently.");
            Bullet("Live Values", "On each plugin in the Plugins window. Press Read Values, change something in the other plugin, press Read Again, and tick Only What Changed to find the right one. + Screen shows it in the Quick Buttons box.");
            Bullet("Nothing There?", "A plugin only shares things while it is on, and many share nothing. For those, try their live values, commands, saved settings, info bar text, chat lines, or windows.");
            Para("Each plugin decides what it shares. Starflow does not write other plugins' settings files. To learn what an event sends, it reads the plugin's own file on your PC.");
            Bullet("Pair Requests", "Lightless Sync and PlayerSync don't share theirs, so the Pair Request cards reach into the plugin itself. That is off until you allow it in Settings, and a link that no longer fits switches itself off.");
            ImGui.EndTabItem();
        }
        if (Tab("Controlling Other Plugins", "controlling"))
        {
            Para("Most plugins can be driven without a card of their own. Try these in order.");
            Bullet("Its Own Command", "Many plugins have a slash command that does what you want. Put it in a Command card. Browse Commands on that card lists the commands of every plugin that is on, and For Your Plugins has ready-made ones for Splatoon, Umbra, DelvUI, Simple Tweaks, Text to Talk, and more.");
            Bullet("A Function It Shares", "The Plugins window lists what each plugin shares. Add one as a Plugin Function card.");
            Bullet("On and Off", "Plugin On or Off switches one plugin. To switch several at once, make a collection in /xlplugins and use a Plugin Collection card. Revert puts both back.");
            Bullet("Cards of Their Own", "Glamourer, Penumbra, Lifestream, Moodles, Honorific, Orchestrion, Customize+, YesAlready, and Pandora's Box have cards, because a command alone does not do the job there.");
            ImGui.Separator();
            Para("Commands are not put back when the flow stops. Add the opposite command to After; for the ready-made ones, Undo It in After does that. HaselTweaks has no command or function for a single tweak, so Plugin On or Off is the way there.");
            Para("Starflow leaves other plugins' settings files alone. It can read a saved setting, but it does not write one.");
            ImGui.EndTabItem();
        }
        if (Tab("Game Options", "options"))
        {
            Para("Every System and UI option a person would set, with what it does. Game bookkeeping such as session and login records is left out. Game setting cards can write the ones marked writable. Hover a name to copy it with a click.");
            string[] sections = ["System", "UI"];
            ImGui.SetNextItemWidth(110);
            Ui.Combo("##section", ref optionSection, sections, sections.Length);
            ImGui.SameLine();
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##find", "find by name or what it does: shadow, bubble, volume", ref optionFilter, 60);
            var section = optionSection == 1 ? "Ui" : "System";
            if (ImGui.BeginTable("options", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY, new Vector2(0, -1)))
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn("Option", ImGuiTableColumnFlags.WidthFixed, 220);
                ImGui.TableSetupColumn("What It Does", ImGuiTableColumnFlags.WidthStretch, 1);
                ImGui.TableSetupColumn("Now", ImGuiTableColumnFlags.WidthFixed, 70);
                ImGui.TableHeadersRow();
                var rows = OptionGuide.All(Actions.OptionNames(section))
                    .Where(r => optionFilter.Length == 0
                        || r.Name.Contains(optionFilter, StringComparison.OrdinalIgnoreCase)
                        || r.Entry.Text.Contains(optionFilter, StringComparison.OrdinalIgnoreCase)
                        || r.Entry.Group.Contains(optionFilter, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(r => r.Entry.Group, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
                var group = string.Empty;
                foreach (var (name, entry) in rows)
                {
                    if (entry.Group != group)
                    {
                        group = entry.Group;
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        ImGui.TextColored(Ui.Teal, group);
                    }
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(name);
                    if (ImGui.IsItemClicked()) ImGui.SetClipboardText(name);
                    ImGui.TableNextColumn();
                    ImGui.TextWrapped(entry.Text);
                    ImGui.TableNextColumn();
                    ImGui.TextDisabled(plugin.Engine.Last.LoggedIn ? Actions.ReadOption(section, name) : "-");
                }
                ImGui.EndTable();
            }
            ImGui.EndTabItem();
        }
        if (Tab("Tokens", "tokens"))
        {
            Para("Commands, chat notices, search comments, and webhooks fill these when they run. Unknown tokens stay as written. Saved values are {v:name}, with the name you gave them.");
            var world = plugin.Engine.Last;
            if (ImGui.BeginTable("tokens", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable))
            {
                ImGui.TableSetupColumn("Token", ImGuiTableColumnFlags.WidthFixed, 110);
                ImGui.TableSetupColumn("What", ImGuiTableColumnFlags.WidthStretch, 1);
                ImGui.TableSetupColumn("Now", ImGuiTableColumnFlags.WidthStretch, 1);
                ImGui.TableHeadersRow();
                foreach (var token in Tokens.All)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted("{" + token.Name + "}");
                    if (ImGui.IsItemClicked()) ImGui.SetClipboardText("{" + token.Name + "}");
                    ImGui.TableNextColumn();
                    ImGui.TextWrapped(token.Hint);
                    ImGui.TableNextColumn();
                    ImGui.TextDisabled(world.LoggedIn ? token.Read(world) : "-");
                }
                ImGui.EndTable();
            }
            ImGui.TextDisabled("Click a token to copy it.");
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Commands"))
        {
            Code("/starflow, /flow, or /fl", "open Starflow. All three take everything below");
            Code("/fl Name", "run that flow's Do once");
            Code("/fl stop Name", "run After, then revert");
            Code("/fl on Name", "switch on a flow or a folder. off and toggle work the same way");
            Code("/fl try Name", "run it for a minute, then put things back");
            Code("/fl timer 10 Tea", "a 10 minute timer, also 90s or 1h; /fl timer off Tea stops it");
            Code("/fl why Name", "why it is on or off");
            Code("/fl dry Name", "every stage, without sending");
            Code("/fl now", "which flows are on");
            Code("/fl zone", "where you are: place, job, world, housing, weather");
            Code("/fl plugins", "what your other plugins are doing and sharing");
            Code("/fl values", "what your flows have saved");
            Code("/fl log", "what each flow did, and why");
            Code("/fl check", "whether every part of Starflow works right now");
            Code("/fl pause [seconds]", "pause, or pause for a while");
            Code("/fl resume", "resume");
            Code("/fl prompts", "open Prompts");
            Code("/fl config", "settings");
            Code("/fl help", "this window");
            ImGui.Separator();
            Para("Anything the game or a plugin does with a slash command can be a Command card. Browse... on that card lists every game command, emote, and plugin command. Functions a plugin shares are in the Plugins window. A plugin toggle with neither is out of reach; Starflow does not write other plugins' config files.");
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private static void Para(string text)
    {
        ImGui.TextWrapped(text);
        ImGui.Spacing();
    }

    private static void Bullet(string head, string text)
    {
        ImGui.TextColored(Ui.Teal, head);
        ImGui.SameLine();
        ImGui.TextWrapped(text);
    }

    private static void Code(string code, string text)
    {
        ImGui.TextColored(Ui.Teal, code);
        ImGui.SameLine(200);
        ImGui.TextWrapped(text);
    }
}
