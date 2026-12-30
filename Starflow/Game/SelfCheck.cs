using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Looks at every part that a game patch or a plugin update could break. Reads only.
internal static class SelfCheck
{
    // Ok is null when there is nothing wrong but nothing seen yet either.
    public sealed record Result(string Name, bool? Ok, string Detail)
    {
        public string Word => Ok switch { true => "OK", false => "Problem", _ => "Not Yet" };
    }

    public static List<Result> Results { get; private set; } = [];

    // Plugins Starflow has cards for.
    private static readonly string[] Works = ["Glamourer", "Penumbra", "Lifestream", "Moodles", "Honorific", "YesAlready", "PandorasBox"];

    private static Result Owned(string name, OwnedThing thing)
    {
        var count = thing.Owned().Count;
        var now = thing.Out();
        return new(name, count > 0 ? true : null, $"{count} are yours. {(now == 0 ? "None is out." : thing.Name(now) + " is out.")}");
    }

    private static Result Cost(Plugin plugin)
    {
        var (engine, every) = (plugin.Engine, Math.Max(0.15, plugin.Configuration.PollSec));
        var on = plugin.Configuration.Flows.Count(engine.IsOn);
        World.ReadAllMs();
        var all = World.ReadAllMs();
        return new("Cost of One Check", engine.Checks > 0 ? true : null, engine.Checks == 0 ? $"No check yet. With no flow on and Starflow's window closed, there are none."
            : $"{engine.CheckMs:0.000} ms every {every:0.##} seconds, with {on} flow{(on == 1 ? string.Empty : "s")} on. Looking at everything would take {all:0.000} ms. With no flow on and this window closed, there are no checks.");
    }

    public static void Run(Plugin plugin)
    {
        var cfg = plugin.Configuration;
        var world = World.Capture();
        var list = new List<Result>
        {
            new("Game Snapshot", world.LoggedIn ? world.TerritoryName.Length > 0 : null, world.LoggedIn ? world.Line() : "Log in on a character first."),
            Cost(plugin),
            new("Longest Stalls", true, $"{Stalls.Say(Stalls.Longest())} Getting ready took {WarmUp.TookMs / 1000.0:0.0} seconds, in the background."),
            new("Commands", plugin.CommandNames.Count > 0 ? plugin.CommandNames.Count == OwnCommands.Names.Length ? true : null : false,
                string.Join(", ", plugin.CommandNames) + (plugin.CommandNames.Count < OwnCommands.Names.Length ? " (another plugin has the rest)" : string.Empty)),
            new("Chat Messages", ChatWatch.Seen > 0 ? true : null, ChatWatch.Seen > 0 ? $"{ChatWatch.Seen} seen since Starflow loaded." : "None seen yet. Say something in any channel, then check again."),
            new("Game Messages", GameWatch.Seen > 0 ? true : null, GameWatch.Seen > 0 ? $"{GameWatch.Seen} seen since Starflow loaded. Invites, logins, and party changes come from these." : "None seen yet."),
            new("Emotes", !EmoteWatch.Available ? false : EmoteWatch.Seen > 0 ? true : null,
                !EmoteWatch.Available ? "The game's emote function was not found, likely after a patch. Emote cards wait for a Starflow update; a Chat card on the emote channel still works."
                : EmoteWatch.Seen > 0 ? $"{EmoteWatch.Seen} seen since Starflow loaded." : "Ready, none seen yet. Use /wave, then check again."),
            new("Abilities", !AbilityWatch.Available ? false : AbilityWatch.Seen > 0 ? true : null,
                !AbilityWatch.Available ? "The game's ability function was not found, likely after a patch. Ability cards wait for a Starflow update."
                : AbilityWatch.Seen > 0 ? $"{AbilityWatch.Seen} seen since Starflow loaded." : "Ready, none seen yet. Use Sprint, then check again."),
            new("People Around You", world.People.Count > 0 ? true : null, world.People.Count > 0 ? $"{world.People.Count} players loaded, {world.Nearby} within 30 yalms. {world.People.FindAll(p => p.Music).Count} playing music."
                : "Nobody is around right now."),
            new("Places and Things", world.LoggedIn ? world.Things.Count > 0 || world.Area.Length > 0 || world.FishingHoles.Count > 0 ? true : null : null,
                $"{(world.Area.Length > 0 ? world.Area : "No named area")}, {world.Things.Count} things with a name, {world.FishingHoles.Count} fishing holes in this zone."),
            new("Furniture and Gardens", !world.Housing.InWard ? null : world.Things.Any(t => t.Kind == "furniture") ? true : null, !world.Housing.InWard ? "Visit a housing ward or a house, then check again."
                : $"{world.Things.Count(t => t.Kind == "furniture")} placed around you. {(world.Things.Where(t => t.Kind == "furniture").MinBy(t => t.Far) is { } near ? $"The closest is {near.Name}, {near.Far:0} yalms away." : string.Empty)}"),
            new("Bags and Gear", !world.LoggedIn ? null : world.Belongings is not null, world.Belongings is not { } mine ? "Log in on a character first."
                : $"{mine.FreeSlots} free slots, {mine.Gil:N0} gil, lowest durability {mine.LowestDurability}%, {mine.Bonded} at full spiritbond."),
            new("Dailies and Retainers", !world.LoggedIn ? null : Dailies.All.Any(d => d.Key != Dailies.Roulettes && world.Daily(d.Key, null) is not null) ? true : null, !world.LoggedIn ? "Log in on a character first."
                : string.Join(", ", Dailies.All.Where(d => d.Key != Dailies.Roulettes).Select(d => $"{d.Label} {(world.Daily(d.Key, null) is { } have ? have.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "not known yet")}")) + "."),
            new("Gear Sets and HUD", !world.LoggedIn ? null : Wardrobe.Sets().Count > 0 && Wardrobe.Layout() > 0 ? true : null, !world.LoggedIn ? "Log in on a character first."
                : $"{Wardrobe.Sets().Count} gear sets, {(Wardrobe.Worn() is { } on ? $"\"{on.Name}\" is on" : "none is on")}, HUD layout {(Wardrobe.Layout() is > 0 and var layout ? layout.ToString() : "not readable")}."),
            new("Party Finder", !world.LoggedIn ? null : PartyFinder.Ready, !world.LoggedIn ? "Log in on a character first." : !PartyFinder.Ready ? "The recruitment form could not be read, likely after a patch."
                : (world.PartyFinderComment.Length > 0 ? $"Your comment is \"{PartyFinderText.Fit(world.PartyFinderComment)}\"." : "No comment yet.") + (PartyFinder.Current() is { } form ? $" Set to: {PartyFinderText.Say(form)}." : string.Empty)),
            Owned("Minions", OwnedThing.Minions), Owned("Mounts", OwnedThing.Mounts), Owned("Fashion Accessories", OwnedThing.Accessories),
            new("Game Windows", world.LoggedIn ? world.Windows.Names.Count > 0 : null, world.LoggedIn ? $"{world.Windows.Names.Count} parts of the game's screen are showing. Windows open: {(WindowTable.OpenNow(world.Windows) is { Count: > 0 } open ? string.Join(", ", open) : "none")}." : "Log in first."),
            new("Mute a Bard", BardMute.Silenced > 0 ? true : null, !cfg.MuteBards ? "Off in Settings." : BardMute.Silenced > 0 ? $"{BardMute.Silenced} notes turned down since Starflow loaded." : BardMute.Active ? "On, and no notes from that bard yet." : "Ready, and no flow is using it."),
            new("Speech", Speech.Available, Speech.Available ? "Windows speech is there." : "No Windows speech here. Say Out Loud cards play a sound instead."),
            new("Plugin List", Bridges.Plugins().Count > 0, $"{Bridges.Plugins().Count(p => p.Loaded)} on, {Bridges.Plugins().Count} installed."),
            new("Plugin Functions", Bridges.Shared.All().Count > 0 ? true : false, Bridges.Shared.All().Count > 0 ? $"{Bridges.Shared.All().Count} shared by other plugins." : "Could not read what plugins share, likely after a Dalamud update."),
        };
        var events = Bridges.Shared.All().Where(e => e.Kind == IpcKind.Event).ToList();
        list.Add(new("Plugin Events", events.Exists(e => e.Listenable) ? true : null, Bridges.ReadingShapes ? "Still reading what plugins send. Check again in a few seconds."
            : $"{events.Count(e => e.Listenable)} can be heard, {events.Count(e => !e.Listenable)} can't."));
        var bar = Bridges.InfoBarNow();
        list.Add(new("Info Bar and Plugin Windows", bar.Count > 0 || PluginWindows.Open().Count > 0 ? true : null, $"{bar.Count} entries showing, {PluginWindows.Open().Count} plugin windows open."));
        list.Add(new("Pair Requests", !cfg.SyncLinks ? null : !Array.Exists(Bridges.SyncLinks, l => l.Broken is not null),
            !cfg.SyncLinks ? "Off in Settings." : string.Join(". ", Bridges.SyncLinks.Select(l => $"{l.Label}: {Bridges.SyncState(l)}"))));
        foreach (var name in Works)
        {
            var found = Bridges.FindPlugin(name);
            list.Add(new(name, found is null ? null : found.Loaded ? true : null, found is null ? "Not installed. Only its own cards need it." : $"{found.Line()}, v{found.Version}"));
        }
        list.Add(new("Saving", cfg.Saver.State switch { SaveState.Failed => false, SaveState.Saved when cfg.Saver.At is not null => true, _ => null },
            cfg.Saver.State == SaveState.Failed ? cfg.Saver.Error : cfg.Saver.At is { } at ? $"Last saved and read back at {at:HH:mm:ss}." : "Nothing to save since Starflow loaded."));
        (string Name, int Count)[] lists = [("zones", GameData.Zones().Count), ("duties", GameData.Duties().Count), ("effects", GameData.Effects().Count), ("areas", GameData.Areas().Count),
            ("fishing holes", GameData.Holes().Count), ("furnishings", GameData.Furnishings().Count), ("worlds", GameData.Worlds().Count), ("emotes", GameData.EmoteRows().Count)];
        list.Add(new("Pick Lists", lists.All(l => l.Count > 0), string.Join(", ", lists.Select(l => $"{l.Count} {l.Name}")) + "."));
        list.Add(new("Backups", Backups.List().Count > 0 ? true : null, Backups.List() is { Count: > 0 } have ? $"{have.Count} kept, the latest from {have[0].At:ddd d MMM}." : "None yet. The first is made once you have a flow."));
        var gaps = cfg.Flows.Where(f => Catalog.Missing(f).Count > 0).ToList();
        list.Add(new("Your Flows", gaps.Count(f => f.Enabled) == 0, cfg.Flows.Count == 0 ? "None yet." : gaps.Count == 0 ? $"{cfg.Flows.Count}, all ready to run."
            : $"{cfg.Flows.Count}, {gaps.Count} not filled in yet: " + string.Join(", ", gaps.Take(5).Select(f => f.Name))));
        var needs = cfg.Flows.Where(f => f.Enabled).SelectMany(f => f.Cards.Where(c => !c.Off).SelectMany(Catalog.PluginsOf)).Distinct(StringComparer.OrdinalIgnoreCase).Where(p => !Bridges.PluginLoaded(p)).ToList();
        if (needs.Count > 0) list.Add(new("Plugins Your Flows Need", false, "Not running: " + string.Join(", ", needs)));
        Results = list;
    }
}
