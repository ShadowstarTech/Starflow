using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// An event Starflow knows by heart: whose it is, what to call it, and what each piece is. Sends is only filled in
// where the plugin's file doesn't say it.
public sealed record KnownEvent(string Name, string Plugin, string Label, params string[] Pieces)
{
    public Type[]? Sends { get; init; }
}

// Plain names for plugin events: yours first, then the ones below. To add one, add a line here.
public static class EventNames
{
    // Set by the plugin: the name you gave an event, or null.
    public static Func<string, string?> Mine { get; set; } = _ => null;
    public const int NameMax = 40;

    public static readonly KnownEvent[] Known =
    [
        new("Penumbra.StateChanged.V2", "Glamourer", "Someone's Look Changed", "Character") { Sends = [typeof(nint)] },
        new("Penumbra.StateFinalized", "Glamourer", "A Look Is Done Changing", "Character", "Kind") { Sends = [typeof(nint), typeof(int)] },
        new("Moodles.StatusManagerModified", "Moodles", "Someone's Moodles Changed", "Character"),
        new("Moodles.StatusUpdated", "Moodles", "You Edited a Moodle", "Moodle ID", "Deleted"),
        new("Moodles.PresetUpdated", "Moodles", "You Edited a Preset", "Preset ID", "Deleted"),
        new("Honorific.LocalCharacterTitleChanged", "Honorific", "Your Title Changed", "Title"),
        new("CustomizePlus.Profile.OnUpdate", "CustomizePlus", "Someone's Profile Changed", "Character", "Profile ID"),
        new("SimpleHeels.LocalChanged", "SimpleHeels", "Your Height Changed", "Height"),
        new("PetRenamer.OnPlayerDataChanged", "PetRenamer", "You Renamed a Pet", "Names"),
        new("Orch.OrchSongChange", "orchestrion", "Orchestrion's Song Changed", "Song Number"),
        new("Orch.SongChange", "orchestrion", "The Song Changed", "Song Number"),
        new("CharacterSelect.OnCharacterChanged", "CharacterSelectPlugin", "You Switched Character Profile", "Character", "Design"),
        new("AutoRetainer.OnSingleMultiModeFinished", "AutoRetainer", "Multi Mode Is Done with a Character"),
        new("Deliveroo.TurnInStarted", "Deliveroo", "Turn-In Started"),
        new("Deliveroo.TurnInStopped", "Deliveroo", "Turn-In Stopped"),
        new("GatherBuddyReborn.AutoGatherEnabledChanged", "GatherBuddyReborn", "Auto-Gather Went On or Off", "On"),
        new("GatherBuddyReborn.AutoGather.RunFinished", "GatherBuddyReborn", "Gathering Is Done", "Details"),
        new("Questionable.QuestCompleted", "Questionable", "A Quest Is Done", "Quest"),
        new("Questionable.Stopped", "Questionable", "Questionable Stopped", "Quest", "Why"),
        new("Questionable.StepChanged", "Questionable", "The Quest Moved On", "Quest", "Sequence", "Step"),
        new("ICE.MissionCompleted", "ICE", "A Mission Is Done"),
        new("Lifestream.OnHouseEnterError", "Lifestream", "Couldn't Enter the House"),
        new("AllaganTools.RetainerChanged", "InventoryTools", "You Opened a Retainer", "Retainer ID"),
        new("AetherBags.OnInventoryOpened", "AetherBags", "The Bags Opened"),
        new("AetherBags.OnInventoryClosed", "AetherBags", "The Bags Closed"),
        new("SealBreaker.FarmStopped", "SealBreaker", "Seal Farming Stopped", "Why"),
        new("MOGTOME.OnRunStatusChanged", "MOGTOME", "The Run Changed", "Status"),
        new("Knightshopper.Purchase.Finished", "Knightshopper", "Shopping Is Done", "ID", "Count", "Details"),
    ];

    private static readonly Dictionary<string, KnownEvent> byName = Known.ToDictionary(k => k.Name, StringComparer.Ordinal);

    public static KnownEvent? Find(string? name) => byName.GetValueOrDefault((name ?? string.Empty).Trim());

    // Yours, or the built-in one. Null for one that only has the plugin's own name.
    public static string? Named(string? name)
    {
        var key = (name ?? string.Empty).Trim();
        return Mine(key) is { Length: > 0 } mine ? mine : Find(key)?.Label;
    }

    public static string Label(string? name) => Named(name) ?? IpcNames.Short(name);

    public static string Piece(string? name, int index) => Find(name) is { } known && index < known.Pieces.Length ? known.Pieces[index] : $"Piece {index + 1}";
}
