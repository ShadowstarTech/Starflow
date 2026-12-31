<a id="readme-top"></a>

<div align="center">

<!-- ░░ HERO ░░ banner follows the viewer's light/dark theme. Edit template.json, then run: python tools/template.py build -->
<a href="https://github.com/ShadowstarTech/Starflow">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/banner-dark.svg">
    <source media="(prefers-color-scheme: light)" srcset="assets/banner-light.svg">
    <img alt="Starflow - Read the stars, set your course. When the realm changes, your setup follows." src="assets/banner-dark.svg" width="100%">
  </picture>
</a>

<img alt="Starflow icon" src="images/icon.png" width="96">

<!-- ░░ BRAND CHIPS ░░ -->
<p>
  <a href="#-install"><img alt="Install" src="https://img.shields.io/badge/Install-Dalamud_repo-1b1e23?style=for-the-badge&logo=github&logoColor=c9ced6&labelColor=0b0c0e"></a>
  <a href="flows"><img alt="Shared flows" src="https://img.shields.io/badge/Shared-flows-1b1e23?style=for-the-badge&logo=files&logoColor=c9ced6&labelColor=0b0c0e"></a>
  <a href="https://shadowstar.tech"><img alt="Website" src="https://img.shields.io/badge/Website-shadowstar.tech-1b1e23?style=for-the-badge&logo=safari&logoColor=c9ced6&labelColor=0b0c0e"></a>
  <a href="https://github.com/ShadowstarTech"><img alt="GitHub" src="https://img.shields.io/badge/GitHub-ShadowstarTech-1b1e23?style=for-the-badge&logo=github&logoColor=white&labelColor=0b0c0e"></a>
</p>

<!-- ░░ LIVE STATUS CHIPS ░░ version reads the .csproj, status reads template.json, the rest come from GitHub -->
<p>
  <a href="CHANGELOG.md"><img alt="Version" src="https://img.shields.io/badge/dynamic/xml?url=https://raw.githubusercontent.com/ShadowstarTech/Starflow/star/Starflow/Starflow.csproj&query=//Version&label=version&style=flat-square&color=c9ced6&labelColor=0b0c0e"></a>
  <a href="template.json"><img alt="Status" src="https://img.shields.io/badge/dynamic/json?url=https://raw.githubusercontent.com/ShadowstarTech/Starflow/star/template.json&query=$.status&label=status&style=flat-square&color=d29922&labelColor=0b0c0e"></a>
  <a href="https://github.com/ShadowstarTech/Starflow/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/ShadowstarTech/Starflow/build.yml?branch=star&style=flat-square&label=build&labelColor=0b0c0e"></a>
  <a href="https://github.com/ShadowstarTech/Starflow/releases"><img alt="Release" src="https://img.shields.io/github/v/release/ShadowstarTech/Starflow?include_prereleases&style=flat-square&color=8b929b&labelColor=0b0c0e"></a>
  <img alt="Dalamud API 15" src="https://img.shields.io/badge/Dalamud-API_15-5ac8b4?style=flat-square&labelColor=0b0c0e">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512bd4?style=flat-square&logo=dotnet&logoColor=white&labelColor=0b0c0e">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/github/license/ShadowstarTech/Starflow?style=flat-square&color=8b929b&labelColor=0b0c0e"></a>
  <br>
  <a href="https://github.com/ShadowstarTech/Starflow/commits/star"><img alt="Last commit" src="https://img.shields.io/github/last-commit/ShadowstarTech/Starflow/star?style=flat-square&color=c9ced6&labelColor=0b0c0e"></a>
  <a href="https://github.com/ShadowstarTech/Starflow/issues"><img alt="Issues" src="https://img.shields.io/github/issues/ShadowstarTech/Starflow?style=flat-square&color=c9ced6&labelColor=0b0c0e"></a>
  <a href="https://github.com/ShadowstarTech/Starflow/stargazers"><img alt="Stars" src="https://img.shields.io/github/stars/ShadowstarTech/Starflow?style=flat-square&color=c9ced6&labelColor=0b0c0e&logo=github"></a>
</p>

**Conditional setups for FINAL FANTASY XIV, built on Dalamud.**<br>
<sub><i>Settings, commands, online status, alerts, Glamourer, Penumbra, Moodles, plugin collections and Lifestream travel that switch on their own when the realm around you changes.</i></sub>

<!-- ░░ NAV CHIPS ░░ -->
<p>
  <a href="#-features"><img alt="Features" src="https://img.shields.io/badge/✨_Features-1b1e23?style=flat-square"></a>
  <a href="#-install"><img alt="Install" src="https://img.shields.io/badge/⚡_Install-1b1e23?style=flat-square"></a>
  <a href="#-how-a-flow-works"><img alt="How a Flow Works" src="https://img.shields.io/badge/🧭_How_a_Flow_Works-1b1e23?style=flat-square"></a>
  <a href="#%EF%B8%8F-commands"><img alt="Commands" src="https://img.shields.io/badge/⌨️_Commands-1b1e23?style=flat-square"></a>
  <a href="#%EF%B8%8F-roadmap"><img alt="Roadmap" src="https://img.shields.io/badge/🗺️_Roadmap-1b1e23?style=flat-square"></a>
  <a href="#-faq"><img alt="FAQ" src="https://img.shields.io/badge/❓_FAQ-1b1e23?style=flat-square"></a>
</p>

<img src="assets/divider.svg" width="70%" alt="">

</div>

## ✨ About

**Starflow** watches where you are and what's going on around you, and sets things up to match. Walk into your house and your housing settings, glamour and mods switch over. Queue into a duty and your combat setup takes over. Leave, and everything goes back the way it was.

A **flow** is a short stack of cards: *When* this is true, *Do* these things, *Until* that happens, *After* clean up. No scripting, no macros to babysit.

> [!TIP]
> New here? Open **Templates** in the plugin, or browse the [library of shared flows](flows): alerts, status, sound, looks, and more, each ready to add. Everything you add comes in switched off, so you can read it first.

## 🚀 Features

<table>
  <tr>
    <td width="33%" valign="top">
      <h3>🧭 Conditions</h3>
      Zone, duty, housing address, party, job, role, level, character, world, schedule, clock, weather now or soon, resets, bags and gear, mount, nearby players, online status, target, a roll of the dice and more. Match all or any, and negate any card.
    </td>
    <td width="33%" valign="top">
      <h3>⚡ Reactions</h3>
      HP, MP, GP or CP, effects on you or your party, enemies targeting you, damage taken, party members down, chat by channel, sender and text, emotes by you or at you, and abilities you use or have used on you. Tells, invites, friends logging in, commendations, and duty pops too.
    </td>
    <td width="33%" valign="top">
      <h3>🎛️ Actions</h3>
      Game settings, commands, online status, search comment, Party Finder text, gear sets, HUD layouts, Glamourer designs, Penumbra mods and collections, plugin collections, YesAlready and Pandora's Box switches, functions other plugins share, Moodles, a title over your name, minions, mounts, Lifestream travel, and webhooks. Alerts as a toast, a banner, a game sound or your own file, speech, or a flashing taskbar.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>↩️ Revert</h3>
      What a flow changed goes back when it ends: settings, status, glamour, mods, titles and plugin switches. Flows can also wait while another plugin is busy. Priority decides who wins when two flows want the same thing.
    </td>
    <td valign="top">
      <h3>🔗 Share Codes</h3>
      Copy any flow, or a whole folder, as one short <code>SF1.</code> line for a post or message. Webhook URLs stay out of codes. Paste a code into Import to bring it in.
    </td>
    <td valign="top">
      <h3>📚 Shared Flows</h3>
      Search the <a href="flows">library</a> right from the plugin, preview a flow's cards, and add it in one click. Publish your own without an account.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>🗂️ Folders and Quick Buttons</h3>
      Switch a whole folder at once, such as Raid Night, by hand or from another flow. Put flows on a small bar on screen, or in the server info bar.
    </td>
    <td valign="top">
      <h3>🧪 Try It</h3>
      Run a flow for a minute and see what it does, then everything goes back. Or pretend one condition is true.
    </td>
    <td valign="top">
      <h3>🌱 Get Started</h3>
      Pick what you care about, such as raiding, crafting, or role play, and it brings in a few flows to begin with. Or let <b>Build It With Me</b> ask you what should happen and when.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>🏮 Venues</h3>
      Opening hours, a door count without names, notes on your regulars, and a greeting once a night for each guest.
    </td>
    <td valign="top">
      <h3>🎶 Set List</h3>
      Keep tonight's songs in order. The one you're playing goes in your title or comment, and one button moves on.
    </td>
    <td valign="top">
      <h3>🎬 Scenes</h3>
      Music, outfit, title, Moodle, and walking in one switch, put back together when you're done.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>💾 Saved Values</h3>
      A flow can remember something, such as a comment, a count, or what a plugin answers, and use it later as <code>{v:name}</code>. Values last through logging out.
    </td>
    <td valign="top">
      <h3>🎭 Moodles Savestate</h3>
      Remembers which Moodle of a set you had on, and puts it back after a login, zone change, or world visit.
    </td>
    <td valign="top">
      <h3>🧾 Activity and Backups</h3>
      See what each flow did and why, bring back a deleted flow, go back to an earlier day, and check that every part still works after a patch.
    </td>
  </tr>
</table>

<details>
<summary><b>Feature Status at a Glance</b></summary>
<br>

![Flows](https://img.shields.io/badge/When_%2F_Do_%2F_Until_%2F_After-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Revert](https://img.shields.io/badge/Revert_and_priority-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Share](https://img.shields.io/badge/Share_codes-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Shared](https://img.shields.io/badge/Shared_flows_browser-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Character](https://img.shields.io/badge/Per--character_on%2Foff-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Plugin control](https://img.shields.io/badge/Plugin_control_card-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Emote](https://img.shields.io/badge/Emote_card-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Plugin links](https://img.shields.io/badge/Plugin_states_and_functions-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Variables](https://img.shields.io/badge/Saved_values-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Alerts](https://img.shields.io/badge/Toast_and_banner_alerts-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Moodles](https://img.shields.io/badge/Moodles-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Random](https://img.shields.io/badge/Random_picks-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Nearby](https://img.shields.io/badge/People_and_places-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Titles](https://img.shields.io/badge/Custom_titles-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Sounds](https://img.shields.io/badge/Your_own_sounds-✔-2ea043?style=flat-square&labelColor=0b0c0e)

</details>

## 🖼️ Preview

<div align="center">
  <img src="assets/screens/panel.png" width="80%" alt="Starflow main window: the flow list on the left, a flow's When, Do, Until and After sections in the middle, and the list of condition cards with a short hint for each">
  <br>
  <sub>The main window, with the condition list open. Captured on 0.0.1.0.</sub>
</div>

## ⚡ Install

1. In game, open `/xlsettings` → **Experimental**.
2. Under **Custom Plugin Repositories**, add the line below, tick it, and save.

   ```text
   https://raw.githubusercontent.com/ShadowstarTech/XIV/main/repo.json
   ```

3. Open `/xlplugins`, search for **Starflow**, and install.

Open it with `/starflow`, `/flow` or `/fl`. All three work the same.

> [!NOTE]
> For the next version early, turn on **Get plugin testing builds** in `/xlsettings` → **Experimental**, then right-click Starflow in the plugin installer and pick **Receive plugin testing versions**.

## 🧭 How a Flow Works

A flow is four sections, read top to bottom. Cards are the nodes.

| Section | What it is |
|:--|:--|
| **When** | Conditions. All or any. A card can be set to Not. Drag a card to move it, or right-click it to copy or duplicate it. Empty means the flow stays off. |
| **Do** | What runs on the way in, in order. A command repeats up to 30 times. Wait delays the next card, for a set or a random time; When and Until are still checked. Only If picks which cards run, Ask a Question waits for your answer, and Do Again starts over. |
| **Until** | Optional. Ends the flow while When is still true. It stays off until When goes false. |
| **After** | What runs on the way out, every time. |

<details>
<summary><b>Every Condition, Reaction and Action</b></summary>
<br>

**Conditions:** state (such as GPose, mounted, or at character select), duty, place, zone, region, housing address, party size (with or without chocobo and pet), job, role, level, character, world, home or visiting, data center, schedule, clock range, weekday, how often the other cards came true, one thing after another, every so often, one group of cards or another, dailies and retainers (ventures, roulettes, leves, tomestones, and more), resets and events (daily, weekly, ocean fishing, GATEs, the Cactpot drawing, the housing lottery, and more), weather now or coming up, bag space, items, gil, gear durability and spiritbond, another flow, mount, nearby count (how many, in how tight a space) or name, a nearby player and what they are doing (with or without an effect, or targeting someone you name), a chance in percent, a spot you saved, a named area, something near you, a fishing hole, your minion, online status, target, a saved value, a Moodle you have on.

**Just happened:** a tell, tells you missed, an invite or request, a friend logging in or out, party changes, arriving in a zone or world or logging in, commendations, an item going into your bags, a level up, a pair request in a sync plugin, your look or a Moodle changing, a message on screen, and the queue popping or a duty starting, completing, or wiping. While you're Busy the game turns tells away, so those can't be counted.

**Other plugins:** a plugin that is on, off, installed, not installed, or out of date; what a plugin answers when asked (busy, enabled, a count, a name); a value in its saved settings; an event it announced, piece by piece; what it writes in the server info bar or prints in chat; its window being open; any of these changing.

**Reactions:** HP, MP, GP, or CP (yours, your target's, or the party's, as a number or percent), effects on you, your target, or the party, also ones about to run out, enemies targeting you, damage you just took (from a player or an NPC), party members down, and chat messages by channel, sender, and text.

**Venues:** opening hours (open, closed, or some minutes before), someone new close by once a night for each, the door count reaching a number, and your set list moving to another song.

**Actions:** commands and macros, chat notices, toasts, banners, a flashing taskbar, spoken text, saved values, answering a party invite or ready check, game settings, online status, search comment, the comment, duty, and choices on your Party Finder form (you still post it yourself), gear set, HUD layout, another flow or folder, walking or running, a door count, your set list, a song in Orchestrion, a Customize+ profile, plugin collections, one plugin on or off, Glamourer designs, one glamour item or its dyes, showing or hiding your hat and weapon, Penumbra mods with their options, Penumbra collection, Moodles and presets, a temporary Moodle you design on the card, a line, color, or icon on nameplates (only on your screen), answering a pair request, a custom title (drawn by Starflow, or set in Honorific), a minion, mount, or fashion accessory (picked or random), something to one player (examine, emote, tell, invite, and more), webhooks (Discord or any URL), Lifestream travel (home, FC, apartment, inn, a world, or an aetheryte), a sound only you hear (`<se.1>` to `<se.16>`, the game's menu sounds, or your own .wav, .mp3, or .wma file), a function another plugin shares, YesAlready and Pandora's Box switches, opening a plugin's window, log out, close game.

Do and After cards can run all of them, or one picked at random. One card can also hold several texts, commands, emotes, sounds, titles, designs, or Moodles, and use one each time.

Commands, notices, comments, and webhooks fill tokens such as `{zone} {job} {world} {weather}`; Help lists all of them. One card can hold a whole list, such as 40 zones, with its own any or all. Numbers and hours have pickers. Save a list by name to use it on other cards. Text conditions also take words split on `|`, or a `/regex/`. Help lists every System and UI game option with what it does.

</details>

<details>
<summary><b>Revert, Priority and Card Switches</b></summary>
<br>

**Revert** runs after After and puts things back the way they were: game settings, online status, Glamourer, Penumbra mods, Moodles, titles, minions, mounts, fashion accessories, and plugins or collections a flow turned on or off. Search Comment, Penumbra Collection, and Moodle presets have their own tick for it, **Put Back When the Flow Stops**. If you log out or the game closes while a flow is on, its changes go back after your next login, unless you changed them yourself since. An After card that writes the same thing wins. **Keep** leaves it, for the flow or one card. Higher priority wins a slot; the first owner's original is what comes back.

Each card has a small on/off box. Untick it to keep the card but skip it: it shows greyed out and struck through, and the flow runs as if it were not there. Right-click a card to switch it too. A card can also take a short description; the card shows that in place of its label, and hovering shows both.

**Other plugins:** the **Plugins** button (or `/fl plugins`) lists every installed plugin with the functions, events, commands, and saved settings it offers, and adds any of them to the open flow. **Watch** shows what plugins announce as it happens and turns it into a card, and **Find a Setting** tells you which setting you just changed. Each plugin decides what it shares. Saved settings are read only. A setting can be changed when the plugin shares a function for it or has a slash command. When a plugin also shares a way to read the value, Revert puts the old one back.

Collections use `/xlenablecollection` and `/xldisablecollection`. Dalamud may refuse to toggle a plugin that sits in more than one collection.

At the title screen and character select, only flows that ask for it run. Logging out drops the queue; a half-sent macro does not resume. Quiet options hold flows in combat, cutscenes, duties, zone lines, while targeting or targeted, or while emoting; a flow can ignore them. Prompt mode can show a toast and play a sound when a flow waits for a yes. Settings can remember which flows are on for each character.

</details>

## 📖 Five Short Guides

<details>
<summary><b>1. Your First Flow</b></summary>
<br>

1. Open **Templates**, then **Build It With Me**.
2. Pick when it should happen, such as "I'm in a housing area".
3. Pick what should happen, such as "turn the music down".
4. Choose whether things go back after, then create the flow.
5. Press **Try It** to see it run for a minute. If you like it, tick it on.

</details>

<details>
<summary><b>2. Quieter Duties</b></summary>
<br>

1. Make a new flow. Under **When**, add **Duty** and pick In a Duty.
2. Under **Do**, add **Online Status** and pick Busy.
3. Add **Game Setting** for anything you'd like different inside, such as fewer battle effects.
4. Leave **Revert** on. Your status and settings go back when you leave.

</details>

<details>
<summary><b>3. Alerts While You're in Another Window</b></summary>
<br>

1. Under **When**, add **Tell (DM) Received**, then **State** and pick Game in the Background.
2. Under **Do**, add **Flash the Taskbar** and **Sound**.
3. Add a second flow with **Duty Moment** for the queue pop.
4. If it stays silent, open **Activity** to see whether it ran and why.

</details>

<details>
<summary><b>4. A Night at Your Venue</b></summary>
<br>

1. Press **Venue** and add your **Hours**. Add a few **Regulars** with a note on each.
2. In **Templates → Shared Flows**, add Open for Business, Greet Each Guest Once, A Regular Is Here, and Door Count for the Night.
3. Read each one through, then tick it on.
4. Greetings wait in **Prompts** for your yes. The door count writes the night's total in the Journal when you close.

</details>

<details>
<summary><b>5. Driving Another Plugin</b></summary>
<br>

1. Add a **Command** card and press **For Your Plugins** for ready-made commands. Fill in NAME where you see it.
2. Press **Undo It in After**, so the opposite command runs when the flow stops.
3. For a plugin that isn't listed, open **Plugins** and see which functions, events, and commands it has.
4. Not sure which setting you need? **Plugins → Find a Setting** watches while you change it.

</details>

## 🛡️ Use with Care

Starflow is meant for reacting to what goes on around you, not for playing. Flows that react to HP, effects, enmity, damage, or chat hold off on actions and macros (`/ac`, `/action`, `/macro` and the like). Tokens fill a command's arguments, not the command word.

> [!WARNING]
> **Chat cards let other people trigger your flows.** Anyone who can post in the channels you pick can set off whatever that flow does: emotes, speech, looks, travel. Name the senders, keep the channels narrow, and prefer Prompt mode.

**Pair requests.** Accepting one in a sync plugin loads that person's mods on your PC, and they see yours. The card starts with friends only, and it is off until you allow it in Settings. Sync plugins don't share their requests, so Starflow reaches into them for this, and an update of theirs can break it.

The game settings list sticks to options a person would set. Game bookkeeping, such as session and login records, is left out.

## 📚 Templates, Imports and Shared Flows

Templates and imports come in switched off. Import AndThen and StatusShift rules from the **Import** button.

**Copy Code** makes one short `SF1.` line for a post or message; paste it into **Import** to bring the flow in. Webhook URLs and paths to your sound files are left out of codes.

Flows shared by Shadowstar.tech and other players are in [flows](flows). In game, **Templates → Shared Flows from GitHub...** lists them under headings, with a search; pick one to preview it, then **Add**. Starflow reads that list from GitHub when you open it, and once after the game starts if you have flows from there, to tell you when one has a newer version. You can turn that off in Settings. Right-click a folder in your own list to copy or publish every flow in it at once. Read a flow through before turning it on.

**Share yours:** open a flow and press **Publish**. Give it a name and the idea behind it, look over what goes out, and send it. No account needed. Only settings go out: names, addresses, and other private details are left out. Someone looks at it first, then it shows in the list for everyone.

## ⌨️ Commands

| Command | What it does |
|:--|:--|
| `/starflow`, `/flow`, `/fl` | Open the window. All three take everything below |
| `/fl Name` | Run a flow's Do once (cards that need to be put back are skipped unless the flow is on) |
| `/fl stop Name` | Run After and revert |
| `/fl on Name` · `/fl off Name` · `/fl toggle Name` | Switch a flow or a folder, for a macro or a hotbar |
| `/fl try Name` | Run a flow for a minute, then put things back |
| `/fl why Name` | Print each condition and whether it's true |
| `/fl dry Name` | Print the Do stack without sending it |
| `/fl now` | Print which flows are on |
| `/fl zone` | Print where you are: place, job, world, housing, weather |
| `/fl plugins` | What your other plugins are doing and sharing |
| `/fl buttons` | Show or hide the Quick Buttons |
| `/fl values` | What your flows have saved |
| `/fl log` | What each flow did, and why |
| `/fl check` | Whether every part of Starflow works right now |
| `/fl pause [seconds]` · `/fl resume` | Hold every flow, then let them go |
| `/fl prompts` | Flows, cards, and questions waiting for you |
| `/fl venue` | Opening hours, door count, regulars, and set list |
| `/fl song next` | The next song in your set list; also `back`, `start`, and `stop` |
| `/fl timer 10 Tea` | A 10 minute timer, also `90s` or `1h`; `/fl timer off Tea` stops it |
| `/fl config` · `/fl help` | Settings · Help |

## 🗂️ Project Structure

<!-- AUTO:TREE:START -->
```text
Starflow/
├── .github/          # Build, release and README workflows
│   ├── workflows/
│   └── FUNDING.yml
├── assets/           # Banners, divider, screenshots
│   ├── brand/
│   ├── screens/
│   ├── banner-dark.svg
│   ├── banner-light.svg
│   ├── divider.svg
│   ├── footer-dark.svg
│   ├── footer-light.svg
│   └── social-preview.png
├── flows/            # Shared flows as one-line codes, listed in the plugin
│   └── … 125 files
├── images/           # Plugin icon
│   ├── icon.png
│   └── icon.svg
├── Starflow/         # Plugin source
│   ├── Bridges/
│   ├── Cards/
│   ├── Core/
│   ├── Game/
│   ├── Sharing/
│   ├── Windows/
│   └── … 4 files
├── Starflow.Tests/   # Unit tests
│   └── … 45 files
├── tools/            # README art, auto-blocks, and the shared flows list
│   ├── flows.py
│   └── template.py
├── CHANGELOG.md      # Release history (feeds the README)
├── README.md         # You are here
├── repo.json         # Dalamud plugin manifest
└── template.json     # Name, tagline, links: one place to edit
```
<!-- AUTO:TREE:END -->

## 🗺️ Roadmap

<!-- AUTO:PROGRESS:START -->
<img alt="Roadmap 98%" src="https://img.shields.io/badge/roadmap-43%2F44%20done-2ea043?style=flat-square&labelColor=0b0c0e"/>&nbsp; <code>▰▰▰▰▰▰▰▰▰▰ 98%</code>
<!-- AUTO:PROGRESS:END -->

<!-- ROADMAP:START -->
- [x] When / Do / Until / After flows with revert and priority
- [x] Glamourer, Penumbra, Lifestream and plugin collection cards
- [x] AndThen and StatusShift import
- [x] Share codes and the shared flows browser
- [x] Card on/off, card notes, per-character on/off
- [x] Search in the card list
- [x] Hold flows while another plugin is busy
- [x] Plugin control card (YesAlready, Pandora's Box)
- [x] Emote card: emotes used on you, or by you
- [x] "Say out loud" alerts
- [x] Plugin states, shared functions, saved settings and events
- [x] Publish a flow from inside the plugin
- [x] Toast, banner and taskbar alerts
- [x] Tell, invite, friend online, commendation and duty pop reactions
- [x] Saved values that last through logging out
- [x] Moodles cards and savestate
- [x] Activity log, deleted flows, and daily backups
- [x] Shared flow library with search
- [x] Custom titles, drawn by Starflow or set in Honorific
- [x] Random picks, cooldowns, and holds before starting and stopping
- [x] Nearby players, crowds, spots, and fishing holes
- [x] Minion and player action cards
- [x] Mounts, fashion accessories, and your own sound files
- [x] Chance, and waits of a random length
- [x] Or, timers, and waiting until something is true
- [x] Dailies and retainers, items, and level ups
- [x] A journal, and volumes that fade
- [x] Only If, questions, timers, and lists that start over
- [x] Paste a game macro, copy a flow as text, and a checkup
- [x] Pick lists on every card that names something, and saved lists
- [x] Pickers for numbers and hours
- [x] Party Finder text, garden beds, and placed furniture
- [x] Switch, share, and publish whole folders
- [x] Get Started, Try It, and dragging cards
- [x] Server info bar and Quick Buttons
- [x] Bags, gear, food timers, resets, and weather to come
- [x] Gear sets and HUD layouts
- [x] Build It With Me, plain search, examples, and a simple view
- [x] Opening hours, door count, regulars, and greetings
- [x] Set lists and scenes
- [x] Orchestrion, Customize+, and ready-made plugin commands
- [x] Ability card, and an offer to open links from tells
- [x] Live values from other plugins, text on screen, and a right-click menu for players
- [ ] Mute one bard: built, still being tried out
<!-- ROADMAP:END -->

## 📦 Releases

<!-- AUTO:CHANGELOG:START -->
| Version | Date | Highlight | Changes |
|:--|:--|:--|:-:|
| `0.0.4.8` | 2026-12-31 | Smoother: windows and long lists get ready in the background, so the first open should stall less. Checkup shows which flows cost the most time | 24 |
| `0.0.4.7` | 2026-12-27 | Plugin collections switch again. Starflow read whether one was saved as on, not whether it was on, so some were skipped. It now goes by what is really on | 30 |
| `0.0.4.6` | 2026-12-25 | Folders: switch a whole folder on or off, copy it as one code, or publish it as one listing | 22 |
<!-- AUTO:CHANGELOG:END -->

<sub>Full history in [CHANGELOG.md](CHANGELOG.md).</sub>

## ❓ FAQ

<details>
<summary><b>Does Starflow play the game for me?</b></summary>
<br>
No. It changes your setup to match what's going on: settings, looks, mods, status, travel. Flows that react to combat hold off on actions and macros.
</details>

<details>
<summary><b>Will a flow leave my settings changed?</b></summary>
<br>
Not by default. When a flow ends, Revert puts back what it changed. Tick <b>Keep</b> on a flow or a card to leave the change in place. Unloading the plugin also puts things back, and after a logout or a crash it happens at your next login.
</details>

<details>
<summary><b>Which plugins does it need?</b></summary>
<br>
None to run. Glamourer, Penumbra, Moodles, Honorific and Lifestream cards light up when those plugins are loaded. Any other plugin can be driven through the functions it shares, or its own slash commands on a Command card.
</details>

<details>
<summary><b>I used AndThen or StatusShift.</b></summary>
<br>
Both are retired and replaced by Starflow. Use <b>Import</b> to bring your rules over; they come in switched off.
</details>

## 🤝 Contributing

Ideas, bug reports and shared flows are welcome. Open an [issue](https://github.com/ShadowstarTech/Starflow/issues), or press **Publish** on a flow in the plugin to send it in.

<a href="https://github.com/ShadowstarTech/Starflow/graphs/contributors">
  <img alt="Contributors" src="https://contrib.rocks/image?repo=ShadowstarTech/Starflow&max=24">
</a>

## 🛰️ More from Shadowstar.tech

| Project | What it is | Updated |
|:--|:--|:--|
| [**LightsOn**](https://github.com/ShadowstarTech/LightsOn) | Dalamud plugin | ![updated](https://img.shields.io/github/last-commit/ShadowstarTech/LightsOn?style=flat-square&labelColor=0b0c0e&color=8b929b&label=) |
| [**XIV**](https://github.com/ShadowstarTech/XIV) | Plugin catalog for Dalamud | ![updated](https://img.shields.io/github/last-commit/ShadowstarTech/XIV?style=flat-square&labelColor=0b0c0e&color=8b929b&label=) |

<sub>Browse everything at <a href="https://github.com/orgs/ShadowstarTech/repositories">github.com/ShadowstarTech</a>.</sub>

## ⚖️ Disclaimer

Starflow is a configuration and convenience tool. It offers functional automation for settings, interactions, social tools, other plugins' controls, and cosmetics. It is not intended for combat, gaining an edge over other players, or anything that works against fair gameplay. Please play fair and respect the people around you.

Third-party tools are not supported by Square Enix, and using them is at your own risk. You are responsible for how you set up and use your flows, including any that respond to other players. Starflow is provided as is, without warranty of any kind; see [LICENSE](LICENSE).

Starflow is not affiliated with or endorsed by Square Enix. FINAL FANTASY XIV is a registered trademark of Square Enix Holdings Co., Ltd.

## 📜 License

Released under the [MIT License](LICENSE). © 2026 Shadowstar.tech

<div align="center">
<br>
<a href="#readme-top"><img alt="Back to top" src="https://img.shields.io/badge/↑_Back_to_top-1b1e23?style=flat-square"></a>
<br><br>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/footer-dark.svg">
  <source media="(prefers-color-scheme: light)" srcset="assets/footer-light.svg">
  <img alt="Shadowstar.tech" src="assets/footer-dark.svg" width="100%">
</picture>
</div>
