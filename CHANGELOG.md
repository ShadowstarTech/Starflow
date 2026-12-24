# Changelog

Notable changes to Starflow. Versions follow `0.0.x.0` while Starflow is in testing.

## [Unreleased]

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
