using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Orchestrion's songs, and Customize+ profiles. Names are from each plugin's own IPC.
internal static partial class Bridges
{
    public const string OrchestrionSong = "orchestrion-song";
    public const string CustomizeProfile = "customize-profile";
    public const string SongSlot = "orchestrion";
    public const string ProfileSlot = "customize:";

    // Only the parts used here. Dalamud matches them to Orchestrion's own by name.
    public sealed class OrchestrionText { public string Name { get; set; } = string.Empty; }
    public sealed class OrchestrionEntry { public int Id { get; set; } public Dictionary<string, OrchestrionText> Strings { get; set; } = []; }

    private static List<(string Name, int Id)> orchestrionSongs = [];
    private static List<string> customizeNames = [];
    private static bool askedSongs, askedProfiles;

    // Asked once, when you open the card. Again with Refresh.
    public static List<(string Name, int Id)> OrchestrionSongs(bool again = false)
    {
        if (askedSongs && !again) return orchestrionSongs;
        askedSongs = true;
        if (!TryFunc<List<OrchestrionEntry>>("Orch.AllSongInfo", out var all) || all is null) return orchestrionSongs;
        return orchestrionSongs = [.. all.Where(s => s.Id > 0 && s.Strings is { Count: > 0 })
            .Select(s => ((s.Strings.GetValueOrDefault("en") ?? s.Strings.Values.First()).Name ?? string.Empty, s.Id))
            .Where(s => s.Item1.Trim().Length > 0 && s.Item1 != "N/A")
            .OrderBy(s => s.Item1, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool PlaySong(int id, out string error)
    {
        error = string.Empty;
        if (TryFunc<int, bool>("Orch.PlaySong", id, out var ok) && ok) return true;
        error = "Orchestrion did not answer.";
        return false;
    }

    private static IList<(Guid Id, string Name, string Path, List<(string Name, ushort World, byte Type, ushort SubType)> Characters, int Priority, bool On)>? Profiles() =>
        TryFunc<IList<(Guid, string, string, List<(string, ushort, byte, ushort)>, int, bool)>>("CustomizePlus.Profile.GetList", out var all) ? all : null;

    public static List<string> CustomizeProfiles(bool again = false)
    {
        if (askedProfiles && !again) return customizeNames;
        askedProfiles = true;
        return customizeNames = Profiles() is { } all ? [.. all.Select(p => p.Name).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase)] : [];
    }

    private static bool SwitchProfile(string name, bool on, out string was, out string detail)
    {
        was = string.Empty;
        if (Profiles() is not { } all) { detail = "Customize+ did not answer."; return false; }
        var found = all.Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || p.Path.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count != 1)
        {
            detail = found.Count == 0 ? $"Customize+ has no profile named \"{name}\"." : $"Customize+ has {found.Count} profiles named \"{name}\". Give each its own name.";
            return false;
        }
        var call = on ? "CustomizePlus.Profile.EnableByUniqueId" : "CustomizePlus.Profile.DisableByUniqueId";
        if (!TryFunc<Guid, int>(call, found[0].Id, out var code) || code != 0) { detail = "Customize+ refused it."; return false; }
        was = found[0].On ? "1" : "0";
        detail = $"Customize+ {found[0].Name} {(on ? "on" : "off")}";
        return true;
    }
}
