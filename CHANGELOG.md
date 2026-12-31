# Changelog

Notable changes to Starflow. Versions follow `0.0.x.0` while Starflow is in testing, and the last number goes up for a smaller follow-up.

## [Unreleased]

## [0.0.4.8] - 2026-12-31

- Smoother: windows and long lists get ready in the background, so the first open should stall less. Checkup shows which flows cost the most time
- Build It With Me, in Templates: answer when, what, and what happens after, and it makes the flow
- Search in + Add takes plain words, such as when it rains or turn the music down, and each card has examples you can click
- Simple View, in Settings: only the most used cards and options. New players start with it, and one click shows everything
- Shared Flows can show only the ones for plugins you have
- Venue window (/fl venue): opening hours, a door count, your regulars with notes, and a set list for bards
- New When cards: Opening Hours, Greet Once, Door Count Reached, and Song Change. Greet Once takes one player at a time, once a night for each
- New Do cards: Door Count, Set List, and Walk or Run. A small box on screen moves to the next song, and so does /fl song next
- Your Regulars can be picked on Nearby Player and Highlight a Player, which shows your note above their name on your screen only
- New Scene, in Templates: music, outfit, title, Moodle, walking, and more in one switch, put back together. Right-click a folder for One Flow at a Time
- New text: {opening}, {visitors}, {mostatonce}, {inside}, {regular}, {regularnote}, {whofirst}, {song}, and {nextsong}
- Plugin Control can play a song in Orchestrion and switch a Customize+ profile, and puts both back
- Command cards have ready-made commands for Splatoon, Umbra, DelvUI, Simple Tweaks, Text to Talk, Simple Heels, and Pet Nicknames, and can add the opposite one to After
- Ability or Spell card: when you use one, or a player or enemy uses one on you
- Open a Link card: offers to open a link from a tell or chat. It shows the address and who sent it, and asks first
- Has a Link button on Tell and Chat cards
- Live Value card, and a Live Values tab in the Plugins window: check what is inside a running plugin, also one that shares nothing. Starflow only looks, and leaves passwords and tokens out
- Plugin Status and Set Value can use one part of an answer, such as the first name on a list
- New text: {live:Plugin/Value}, {ask:Plugin.Function}, and {event1/Part}
- Quick Buttons can also show text, such as {zone} or another plugin's status, and run a command. Right-click the bar to add them
- Right-click a player to put them on your Regulars or a saved list of players, also in Chat 2. You can turn it off in Settings
- Plugin Control can pause one YesAlready or Pandora's Box feature for a while
- Say Out Loud can use the EdgeTTS plugin's voices. EdgeTTS sends the text to Microsoft, and the card says so
- Seventeen more shared flows, such as Greet Each Guest Once, A Regular Is Here, Open for Business, and Now Playing Title

## [0.0.4.7] - 2026-12-27

- Plugin collections switch again. Starflow read whether one was saved as on, not whether it was on, so some were skipped. It now goes by what is really on
- Lighter on your PC: Starflow only checks what your flows that are on use, and stops checking when all of them are off. Lists of plugins are read when you open them or press Refresh Plugin List, not on a timer. /fl check shows how long one check takes
- Plugins window, Watch: press Watch and see what plugins announce as it happens, along with the info bar, plugin chat lines, on-screen messages, and plugin windows. + When makes a card from any line
- Plugins window, Find a Setting: press Start, change something in another plugin, press Stop, and see which setting it was
- Many more plugin events can be used, with plain names for popular ones. Give an event a name of your own, and ask for each piece of what it says
- {event} and {event1} to {event5} hold what was said, for use in Do cards
- A plugin that is off shows what it shared the last time it ran, and one that shares nothing says why
- New Do cards, Glamour Item and Show or Hide Gear: one item or only its dyes in one place, your hat, visor, weapon, and ears. What you had comes back when the flow stops
- New Do card, Temporary Moodle: design a Moodle on the card, with live text such as {zone}. It comes off when the flow stops, and yours stay as they are
- New Do cards for nameplates, on your own screen only: Nameplate Line, Highlight a Player, and Nameplate Parts
- New When cards: Moodle Change, Look Change, On-Screen Message, Info Bar Text, Plugin Window, and Pair Request
- Plugin Status, Plugin Setting, and Info Bar Text have When It Changes: true for a few seconds after the answer is a new one
- Chat Message can listen to what plugins print
- How Many Times: the other cards came true, say, 3 times in 10 minutes. In Order: the cards above it, then the ones below, within 30 seconds
- Answer a Pair Request: accept or dismiss pair requests in Lightless Sync and PlayerSync, from friends, people you pick, or anyone. Off until you allow it in Settings, as an update of theirs can break it
- Or, a When and Until card: the cards above it, or the ones below. Every So Often, a timer card: true for a moment every hour, or as often as you like
- Wait Until, a Do and After card: holds the rest until something is true, such as being out of combat, and gives up after a time you set
- New When card, Dailies and Retainers: retainers back from a venture, roulettes, allied society quests, custom deliveries, weekly tomestones, Wondrous Tails, treasure maps, leves, company seals, and MGP
- New When cards, Got an Item and Level Up. {event1} and {event2} say what it was, and how many or which level
- New Do cards, Write in Journal and Copy Text. The journal is a tab in Activity with pages, search, and copy, and stays on your PC
- Volume settings can fade over up to 30 seconds, and fade back when the flow stops
- {target|nobody}: text after a bar is used when there is nothing to fill in. New: {retainers}, {leves}, {allied}, {deliveries}, {tomes}, and {mgp}
- New Do and After cards, Only If, Otherwise, and Either Way: run some cards only when something is true, such as {job} is WHM, and others when it isn't
- Ask a Question: up to four buttons in Prompts, and {answer} for what you picked. Do Again: starts Do over every so often while the flow is on
- Timers: Start a Timer in Do, Timer in When, {t:Tea} for the time left, and a small box on screen. /fl timer 10 Tea starts one by hand
- Paste a Game Macro, in + Add under Do and in Import: each line becomes a card, and its waits become Wait cards
- Activity, Checkup: goes through the flows that are on and lists what is missing, off, or in each other's way. Right-click a flow for Copy as Text
- Flows with a timer, Wait Until, Only If, or Do Again hold off on combat actions and macros, like other flows that react
- The search box over your flows also looks at what is on their cards, and a card tells you when another flow changes the same thing
- Twenty-three more shared flows, such as Retainers Are Back, What Are You Up to Tonight?, Time Is Up, Stretch Break, Duty Diary, Highlight Whoever Sent You a Tell, No Hat in Town, Drenched in the Rain, and Accept Pair Requests from Friends

## [0.0.4.6] - 2026-12-25

- Folders: switch a whole folder on or off, copy it as one code, or publish it as one listing
- New cards about flows: Switch a Flow turns another flow or folder on or off, and Flow State is true while one is running or switched on
- New When card, Bags: free slots, how many you have of an item, or gil
- New When card, Gear: your most worn piece, or pieces at full spiritbond
- New When card, Resets and Events: the daily and weekly resets, Grand Company, levequests, Cosmic Exploration, ocean fishing, GATEs, and the Fashion Report, the Jumbo Cactpot drawing, and the housing lottery, some minutes before or once they start
- Effect can wait until one is running out, such as food with five minutes left
- Weather can be coming up, within the minutes you pick
- New Do cards, Gear Set and HUD Layout. What you had before comes back when the flow stops, and gear waits for a fight to end
- Party Finder Text can set the duty, the party size, and who each spot is open to, taken from your recruitment form
- New Do card, Mute a Bard: one player's music, only for you. It is still being tried out, so it is off until you allow it in Settings
- Search Comment, Penumbra Collection, and Moodle presets can put back what you had: tick Put Back When the Flow Stops. It is on for new cards, and off on the ones you already have
- If you log out or the game closes while a flow is on, what it changed goes back after your next login. Anything you changed yourself since then stays
- Banners can show in GPose and cutscenes. Turn it on in Settings
- New commands: /fl on, off, and toggle for a flow or a folder, and /fl try to run a flow for a minute
- The game's menu sounds can have your own names
- Get Started, in Templates: pick what you care about, and it brings in a few shared flows, switched off
- Try It runs a flow for a minute and puts everything back. Right-click a When card to pretend it is true for a minute
- Flows in the Server Info Bar, and Quick Buttons on screen. Both are off until you turn them on in Settings
- Drag cards to move them
- A shared flow you added tells you when there is a newer version, and Update Mine brings it in
- New tokens: {bagspace}, {gil}, {durability}, {dailyreset}, {weeklyreset}, {oceanboat}, {cactpot}, and {housinglottery}
- Fifteen more shared flows: Jumbo Cactpot Is Drawn Soon, Housing Lottery Is Open, What Is Coming Up, HUD Layout for Duties, HUD Layout While Performing, Raid Night Folder, Fishing Gear at a Fishing Hole, Bags Almost Full, Gear Needs a Repair, Food Is Running Out, Materia Is Ready, Daily Reset Coming Up, Weekly Reset Coming Up, Ocean Fishing Is Boarding, and Rain Is Coming

## [0.0.4.5] - 2026-12-24

- New Do card, Party Finder Text: fills in the comment on your recruitment form, and the objective, languages, and other choices if you want them. You still open the form and post it yourself
- Numbers have a picker: At Least, At Most, Exactly, Between, More Than, Less Than, or Anything But. It is on Level, Party Size, Nearby Count, Nearby Player, Missed Tells, Commendation, HP and the rest, Enmity, Took Damage, and Party Down
- Hours have a picker on Clock Range and Schedule
- Area, Near Something, and Near Fishing have the search list, with the game's named areas, its fishing holes, and every furnishing
- Near Something finds garden beds and anything placed in a house or yard, by name
- Long lists load in the background, so the first card you open should come up without a pause
- /fl check also looks at saving, the lists, furniture around you, and the Party Finder form
- Five more shared flows: Party Finder Text Refill, A Different Party Finder Line Each Time, A Friend Is Nearby, Water the Garden, and Raid Night Reminder
- Card names spell numbers out, such as Level 90 or More

## [0.0.4.4] - 2026-12-24

- The pick list is on the last cards that had a plain text box: Duty, Emote, Role, Target, Nearby Player, Nearby Name, Character, and every card that asks who, such as Tell, Chat, Invited or Asked, Friend Online, Health Change, and Answer or Refuse
- + Add Name on those player cards, for anyone who isn't around right now. The list shows people around you, your party, recent names, and friends
- Duty lists every duty by kind and level, next to Any Dungeon, Any Trial, and the rest. Pick as many as you like
- Role can tell Melee, Physical Ranged, and Magical Ranged DPS apart
- Saved Lists of players work on every card that asks who. A saved list you empty fits nobody, not anyone
- Card names show who they listen to, such as Tell from Any of 5, and Target shows the name it looks for

## [0.0.4.3] - 2026-12-24

- One card can hold a whole list: zones, regions, worlds, data centers, places, weather, jobs, online statuses, mounts, minions, effects, states, and game windows. Tick them, search, add a region or group with Add All, or paste a list
- Saved Lists: name a list, such as Cozy Zones, and use it on other cards. A change on one card reaches the others
- Pick One at Random on one card: give it several texts, commands, emotes, sounds, titles, Glamourer designs, or Moodles, and it uses one each time
- State, Effect, and Game Window lists can ask for any of them or all of them
- A ticked zone matches its whole name, so Mist no longer matches a private house in Mist. Typed text still matches part of a name, and existing cards work as before
- A Saved sign at the top shows Saved, Saving, or Not Saved with the reason. Settings are written once you stop typing, checked on disk, and tried again if that fails
- The flow options are tidier: Folder and Priority, Name and Cooldown, and Hold to Start next to Hold to Stop
- Empty boxes show an example or say what they are for

## [0.0.4.2] - 2026-12-24

- New Do cards: Custom Title, Mount, and Fashion Accessory. The Sound card also plays the game's menu sounds and your own files
- Custom Title: a title over your name with its own color and glow, above or below. Starflow draws it for you alone, or Honorific shows it when that plugin is on. The old one comes back when the flow stops
- Mount and Fashion Accessory work like the Minion card: bring out one, a random one from all of yours or a list, or put it away
- Sound: your own .wav, .mp3, or .wma file with a volume and a Preview button. The path stays on your PC, so Publish and share codes leave it out
- New When card, Chance: true some of the time. It rolls once each time the other cards come true, or again every so often
- A Wait card can take a random length between two times
- Nearby Player can look for someone with or without an effect, or targeting a player you name. Neither is read in PvP
- Help has a Controlling Other Plugins tab
- Four more shared flows: Venue Host Comment, Venue Lights and Music, Venue Title, and Party Finder Text Keeper
- Self-check covers mounts, fashion accessories, and Honorific
- Undo and Redo at the top of the window, for the last 50 changes: deleted, moved, added, or edited cards, flows, and folders. Turning a flow on or off is left alone
- New When card, Game Window: the inventory, map, Party Finder, market board, or any other game window is open. Open Now lists the ones on screen
- Command cards have a Repeat tick. The number of times and the time between them show once it is on
- State has Logged Out, Title Screen, Character Select, and Character Creation. Flows that use one run while no character is in, so a plugin can be on only there. A new template sets that up
- Fixed: a loading screen could count as logging out, which stopped flows and forgot what to put back
- Fixed: changes made with Plugin Control and Plugin Function are put back when you log out
- State has Party Finder Listing Up, for when you're recruiting. Browsing the Party Finder doesn't count
- Last 10 Events, at the bottom of the + Add list in When and Until: a live list of what just happened, such as tells, invites, emotes, and arrivals. Click one to add a card that catches the next one like it
- In the + Add list, Just Happened is now When Something Happens, and Recent is now Recently Used
- The State card has more modes: GPose, Build Mode, Typing, Walking, First Person, HUD Hidden, Idle Camera, At a Summoning Bell, and others. The list is grouped and searchable, and the ones that are true now are green
- Type a mode such as `gpose` in + Add to get a State card already set to it
- A cutscene no longer includes GPose. Settings has a separate GPose pause, on by default
- A flow that waits for a mode is no longer held by the pause for that same mode
- New When card, Health Change: you, a party member, or a player nearby goes down, gets back up, or takes a big hit
- `{who}` is the player who set off the flow, and it stays the same until the flow starts again. `{down}` lists party members who are knocked out
- Player Action can act on Whoever Set Off This Flow. In combat it now waits until the fight is over. Before, it was skipped
- Nearby Player can look for someone who is knocked out
- GPose copies of players are no longer counted as people nearby
- Right-click a card to Copy, Duplicate, or move it between When and Until, or Do and After. + Paste shows next to + Add, in any flow
- Hold and Linger are now called Hold to Start and Hold to Stop, and the flow shows how long until it stops
- A flow that comes true again while After is still waiting drops the rest of After and puts nothing back until it stops again
- Help and the Wait card say what is still checked during a Wait
- Revert now puts back plugins and plugin collections a flow turned on or off. One that was already on stays on
- Cards that Revert can't undo say so, and hovering Revert lists the ones in this flow
- Every time is in seconds, with the unit in the box. Waits, holds, and cooldowns take decimals, such as 1.25, and long ones also show in minutes
- Shorter lines in the + Add list, tips, and Settings. Search still finds cards by the longer words
- The Play button in Settings is back beside the Sound slider

## [0.0.4.1] - 2026-12-23

- Random picks: run one of a flow's Do or After cards at random each time, with a chance for each card. Click All of These next to Do to switch
- Cooldown on every flow: at most one start in so many seconds
- Linger on every flow: When has to stay false this long before the flow stops, so it does not switch off and on at the edge of a crowd or a distance
- Nearby Player card: someone close by and what they are doing, such as playing music, dancing, or targeting you, by name, friends, or party, within 1 to 50 yalms
- Nearby Count can use any distance up to 50 yalms, count around your target, a musician, or a named player, find the tightest group, and leave out your party, friends, or anyone away
- My Spot card: save where you're standing, such as a garden, a door, or a pier, and match when you're close to it
- Near Something card: an aetheryte, summoning bell, market board, door, NPC, and other named things around you
- Area card: a named part of a zone. Near Fishing card: at or near a fishing hole
- Minion cards: summon one, a random one, or one from a list, send it away, and check which one is out. The one you had comes back when the flow stops
- Player Action card: examine, view the adventurer plate, emote, face, target, focus, or mark one player. Tells, invites, friend requests, meld requests, and the blacklist ask you first each time
- `{near}`, `{neardistance}`, `{performer}`, `{tight}`, `{area}`, `{fishingspot}`, and `{minion}` tokens
- Long lists in the card editor have a search box
- Eight more shared flows, among them Mute Far Bards, Random Minion in Each Zone, and Answer Emotes at Random
- Self-check covers people, places, and minions

## [0.0.4.0] - 2026-12-23

- Alerts for what just happened: a tell, an invite, a friend logging in, party changes, arriving somewhere, commendations, and duty pops, each its own When card
- Toast, Banner, and Flash the Taskbar cards, and more styles for Chat Notice
- Missed Tells card, and an optional window with the tells that came while you were Away or in another window. While you're Busy the game turns tells away, so those can't be counted
- Answer or Refuse card: accept or decline a party invite, answer a ready check, refuse duels
- Saved values: a Set Value card remembers something, `{v:name}` uses it anywhere, and it lasts through logging out. Values window (`/fl values`)
- Moodles cards: put one on, take one off, use a preset, or check which one is on
- Moodles Savestate card: remembers which Moodle of a set you had on, and puts it back after a login, zone change, or world visit
- Shared flow library: 51 flows, with headings and search
- Activity window (`/fl log`): what each flow did and why, deleted flows you can bring back, daily backups, and a self-check (`/fl check`)
- Popular plugin picks in the + Add list, such as a plugin being busy
- On and off is one tick now, and the mode is Prompt or Auto. Flows that were set to Off come in unticked
- Hold can go up to two hours
- `{comment}`, `{pfcomment}`, `{moodles}`, `{missed}`, `{friend}`, `{inviter}`, `{commends}`, and more tokens
- Fixed: the shared flows list did not load
- Publish: share a flow with other players from inside Starflow, no account needed. Only settings go out: names, worlds, addresses, designs, mods, collections, and webhook links are left out, and typed text stays out unless you tick it. Each one is looked at before it joins Shared Flows
- Plugins window (`/fl plugins`): every installed plugin with its state, shared functions, events, commands, and saved settings, each ready to add to the open flow as a card
- Plugin state card: on, off, installed, not installed, out of date, blocked, testing, or dev
- Plugin status card: match what a plugin answers through a function it shares
- Plugin setting card: match a value in a plugin's saved settings (read only; passwords, tokens, and webhook links are left out)
- Plugin event card: a plugin announced something in the last few seconds
- Plugin function card: call a function a plugin shares, with a field for each value; puts the old value back on stop when the plugin shares a way to read it
- Plugin control card can open a plugin's window or its settings
- Turning Starflow off leaves a command alone when another plugin already had that name
- Import preview names the plugin functions a flow calls, and the plugins it needs that are missing or off

## [0.0.3.0] - 2026-12-10

- Emote card: an emote used on you, by you, or by anyone nearby, with emote and sender pickers; tokens {emoter} and {emote}
- Say out loud card: spoken text only you hear, with tokens; plays a chat sound where Windows speech is missing
- Plugin control card: YesAlready on/off, one YesAlready feature, YesAlready pause, one Pandora's Box feature; reads first and puts back on stop, and says so when a change is refused
- Busy hold: a quiet option and a PluginBusy state for when AutoRetainer, Artisan, vnavmesh, TextAdvance, Dropbox, Deliveroo, Lifestream, or XA Slave report a run; token {busy}
- README and social preview show the Starflow icon
- Search, groups and recently used cards in the + Add list
- Source sorted into Core, Game, Bridges and Sharing; one file per plugin bridge
- README rebuilt with live status chips, generated banners and self-updating blocks
- Repository links point at ShadowstarTech
- Shared flows and docs changes no longer trigger a plugin build

## [0.0.2.0] - 2026-11-20

- Switch any card off without deleting it; off cards show greyed out and struck through
- Short description per card, shown in place of its label
- Card panel shows details first, with the editor below
- Character card, plus Accessory and Targeted states, and `{targeter}` and `{accessory}` tokens
- Sound card: a chat sound effect only you hear
- `SF1.` share codes: one line for a post or message (webhook URLs left out)
- Shared flows browser: Templates → Shared flows from GitHub
- Remember which flows are on for each character
- Prompt mode can show a toast and play a sound
- Quiet options: while targeting, while targeted, while emoting
- Search comment templates, and `/fl zone`
- StatusShift import: character filter, tells, chat, accessory and targeted rules
- Unloading the plugin puts game settings and Penumbra changes back

## [0.0.1.0] - 2026-11-09

- First testing release as Starflow (renamed from Flow; settings carry over)
- When / Do / Until / After flows with conditions, reactions and actions
- Revert puts back what slotted cards changed
- Glamourer, Penumbra, Lifestream and plugin collection cards
- Import from AndThen and StatusShift
