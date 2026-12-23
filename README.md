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
<sub><i>Settings, commands, online status, Glamourer, Penumbra, plugin collections and Lifestream travel that switch on their own when the realm around you changes.</i></sub>

<!-- ░░ NAV CHIPS ░░ -->
<p>
  <a href="#-features"><img alt="Features" src="https://img.shields.io/badge/✨_Features-1b1e23?style=flat-square"></a>
  <a href="#-install"><img alt="Install" src="https://img.shields.io/badge/⚡_Install-1b1e23?style=flat-square"></a>
  <a href="#-how-a-flow-works"><img alt="How a flow works" src="https://img.shields.io/badge/🧭_How_a_flow_works-1b1e23?style=flat-square"></a>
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
> New here? Open **Templates** in the plugin for ready-made flows, or browse the [shared flows](flows) other players have posted. Everything you add comes in switched off, so you can read it first.

## 🚀 Features

<table>
  <tr>
    <td width="33%" valign="top">
      <h3>🧭 Conditions</h3>
      Zone, duty, housing address, party, job, role, level, character, world, schedule, clock, weather, mount, nearby players, online status, target and more. Match all or any, and negate any card.
    </td>
    <td width="33%" valign="top">
      <h3>⚡ Reactions</h3>
      HP, MP, GP or CP, effects on you or your party, enemies targeting you, damage taken, party members down, chat by channel, sender and text, and emotes used on you.
    </td>
    <td width="33%" valign="top">
      <h3>🎛️ Actions</h3>
      Game settings, commands, online status, search comment, Glamourer designs, Penumbra mods and collections, plugin collections, YesAlready and Pandora's Box switches, functions other plugins share, Lifestream travel, webhooks, sounds and spoken alerts.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>↩️ Revert</h3>
      What a flow changed goes back when it ends: settings, status, glamour, mods and plugin switches. Flows can also wait while another plugin is busy. Priority decides who wins when two flows want the same thing.
    </td>
    <td valign="top">
      <h3>🔗 Share codes</h3>
      Copy any flow as one short <code>SF1.</code> line for a post or message. Webhook URLs stay out of codes. Paste a code into Import to bring it in.
    </td>
    <td valign="top">
      <h3>📚 Shared flows</h3>
      Browse the <a href="flows">flows folder</a> right from the plugin, preview a flow's cards, and add it in one click. AndThen and StatusShift rules import too.
    </td>
  </tr>
</table>

<details>
<summary><b>Feature status at a glance</b></summary>
<br>

![Flows](https://img.shields.io/badge/When_%2F_Do_%2F_Until_%2F_After-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Revert](https://img.shields.io/badge/Revert_and_priority-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Share](https://img.shields.io/badge/Share_codes-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Shared](https://img.shields.io/badge/Shared_flows_browser-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Character](https://img.shields.io/badge/Per--character_on%2Foff-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Plugin control](https://img.shields.io/badge/Plugin_control_card-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Emote](https://img.shields.io/badge/Emote_card-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Plugin links](https://img.shields.io/badge/Plugin_states_and_functions-✔-2ea043?style=flat-square&labelColor=0b0c0e)
![Variables](https://img.shields.io/badge/Saved_values_(GETs)-planned-8b929b?style=flat-square&labelColor=0b0c0e)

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
> Starflow is in testing. Releases are marked pre-release on GitHub and show in the plugin installer as testing builds.

## 🧭 How a flow works

A flow is four sections, read top to bottom. Cards are the nodes.

| Section | What it is |
|:--|:--|
| **When** | Conditions. All or any. A card can be negated. Empty means the flow stays off. |
| **Do** | What runs on the way in, in order. A command repeats up to 30 times. Wait is a delay. |
| **Until** | Optional. Ends the flow while When is still true. It stays off until When goes false. |
| **After** | What runs on the way out, every time. |

<details>
<summary><b>Every condition, reaction and action</b></summary>
<br>

**Conditions:** state, duty, place, zone, region, housing address, party size (with or without chocobo and pet), job, role, level, character, world, home or visiting, data center, schedule, clock range, weekday, weather, mount, nearby count or name, online status, target.

**Other plugins:** a plugin that is on, off, installed, not installed, or out of date; what a plugin answers when asked (busy, enabled, a count, a name); a value in its saved settings; an event it announced.

**Reactions:** HP, MP, GP, or CP (yours, your target's, or the party's, as a number or percent), effects on you, your target, or the party, enemies targeting you, damage you just took (from a player or an NPC), party members down, and chat messages by channel, sender, and text.

**Actions:** commands and macros, chat notices, game settings, online status, search comment, plugin collections, one plugin on or off, Glamourer designs, Penumbra mods with their options, Penumbra collection, webhooks (Discord or any URL), Lifestream travel (home, FC, apartment, inn, a world, or an aetheryte), a chat sound only you hear (`<se.1>` to `<se.16>`), a function another plugin shares, YesAlready and Pandora's Box switches, opening a plugin's window, log out, close game.

Commands, notices, comments, and webhooks fill tokens such as `{zone} {job} {world} {weather}`; Help lists all of them. Text conditions take words split on `|`, or a `/regex/`. Help lists every System and UI game option with what it does.

</details>

<details>
<summary><b>Revert, priority and card switches</b></summary>
<br>

**Revert** runs after After and puts back what slotted cards replaced: game settings, online status, Glamourer, and Penumbra mods. An After card that writes the same thing wins. **Keep** leaves it, for the flow or one card. Higher priority wins a slot; the first owner's original is what comes back.

Each card has a small on/off box. Untick it to keep the card but skip it: it shows greyed out and struck through, and the flow runs as if it were not there. Right-click a card to switch it too. A card can also take a short description; the card shows that in place of its label, and hovering shows both.

**Other plugins:** the **Plugins** button (or `/fl plugins`) lists every installed plugin with the functions, events, commands, and saved settings it offers, and adds any of them to the open flow. Each plugin decides what it shares. Saved settings are read only. A setting can be changed when the plugin shares a function for it or has a slash command. When a plugin also shares a way to read the value, Revert puts the old one back.

Collections use `/xlenablecollection` and `/xldisablecollection`. Dalamud may refuse to toggle a plugin that sits in more than one collection.

Nothing runs on the title screen. Logging out drops the queue; a half-sent macro does not resume. Quiet options hold flows in combat, cutscenes, duties, zone lines, while targeting or targeted, or while emoting; a flow can ignore them. Prompt mode can show a toast and play a sound when a flow waits for a yes. Settings can remember which flows are on for each character.

</details>

## 🛡️ Use with care

Starflow is meant for reacting to what goes on around you, not for playing. Flows that react to HP, effects, enmity, damage, or chat hold off on actions and macros (`/ac`, `/action`, `/macro` and the like). Tokens fill a command's arguments, not the command word.

> [!WARNING]
> **Chat cards let other people trigger your flows.** Anyone who can post in the channels you pick can set off whatever that flow does: emotes, speech, looks, travel. Name the senders, keep the channels narrow, and prefer Prompt mode.

The game settings list sticks to options a person would set. Game bookkeeping, such as session and login records, is left out.

## 📚 Templates, imports and shared flows

Templates and imports come in switched off. Import AndThen and StatusShift rules from the **Import** button.

**Copy code** makes one short `SF1.` line for a post or message; paste it into **Import** to bring the flow in. Webhook URLs are left out of codes.

Flows shared by Shadowstar.tech and other players are in [flows](flows). In game, **Templates → Shared flows from GitHub...** lists them by name and description; pick one to preview it, then **Add**. Starflow reads that list from GitHub only when you open it. Read a flow through before turning it on.

**Share yours:** open a flow and press **Publish**. Give it a name and one line on what it does, look over what goes out, and send it. No account needed. Someone looks at it first, then it shows in the list for everyone.

## ⌨️ Commands

| Command | What it does |
|:--|:--|
| `/starflow`, `/flow`, `/fl` | Open the window. All three take everything below |
| `/fl Name` | Run a flow's Do once (skips slotted cards unless the flow is on) |
| `/fl stop Name` | Run After and revert |
| `/fl why Name` | Print each condition and whether it's true |
| `/fl dry Name` | Print the Do stack without sending it |
| `/fl now` | Print which flows are on |
| `/fl zone` | Print where you are: place, job, world, housing, weather |
| `/fl plugins` | What your other plugins are doing and sharing |
| `/fl pause [seconds]` · `/fl resume` | Hold every flow, then let them go |
| `/fl prompts` | Flows and cards waiting for a yes |
| `/fl config` · `/fl help` | Settings · Help |

## 🗂️ Project structure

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
├── flows/            # Shared flows, listed in the plugin's Shared flows browser
│   ├── away-in-the-inn.json
│   ├── busy-hours.json
│   ├── index.json
│   ├── mouse-window-lock.json
│   └── README.md
├── images/           # Plugin icon
│   ├── icon.png
│   └── icon.svg
├── Starflow/         # Plugin source
│   ├── Bridges/
│   ├── Core/
│   ├── Game/
│   ├── Sharing/
│   ├── Windows/
│   └── … 4 files
├── Starflow.Tests/   # Unit tests
│   └── … 10 files
├── submit/           # Web service behind Publish
│   ├── package.json
│   ├── schema.sql
│   ├── worker.js
│   ├── worker.test.mjs
│   └── wrangler.toml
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
<img alt="Roadmap 75%" src="https://img.shields.io/badge/roadmap-12%2F16%20done-2ea043?style=flat-square&labelColor=0b0c0e"/>&nbsp; <code>▰▰▰▰▰▰▰▰▱▱ 75%</code>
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
- [ ] Toast and full-screen banner alerts
- [ ] Party invite, friend online, tell and commendation reactions
- [ ] Saved values (GETs) that carry across logouts
- [ ] Moodles and Honorific cards
<!-- ROADMAP:END -->

## 📦 Releases

<!-- AUTO:CHANGELOG:START -->
| Version | Date | Highlight | Changes |
|:--|:--|:--|:-:|
| `Unreleased` | — | Publish: share a flow with other players from inside Starflow, no account needed. It shows everything that goes out, points out character names and house addresses, takes webhook links out, and is looked at before it joins Shared flows | 10 |
| `0.0.3.0` | 2026-12-10 | Emote card: an emote used on you, by you, or by anyone nearby, with emote and sender pickers; tokens {emoter} and {emote} | 10 |
| `0.0.2.0` | 2026-11-20 | Switch any card off without deleting it; off cards show greyed out and struck through | 13 |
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
Not by default. When a flow ends, Revert puts back what its slotted cards changed. Tick <b>Keep</b> on a flow or a card to leave the change in place. Unloading the plugin also puts things back.
</details>

<details>
<summary><b>Which plugins does it need?</b></summary>
<br>
None to run. Glamourer, Penumbra and Lifestream cards light up when those plugins are loaded. Any other plugin can be driven through the functions it shares, or its own slash commands on a Command card.
</details>

<details>
<summary><b>I used AndThen or StatusShift.</b></summary>
<br>
Both are retired and replaced by Starflow. Use <b>Import</b> to bring your rules over; they come in switched off.
</details>

## 🤝 Contributing

Ideas, bug reports and shared flows are welcome. Open an [issue](https://github.com/ShadowstarTech/Starflow/issues), or add a flow to the [flows](flows) folder with a pull request.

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
