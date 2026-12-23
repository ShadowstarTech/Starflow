using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// Ready-made Plugin Status checks for plugins many players have, so nobody has to know a function's name.
// Names come from each plugin's own published functions. One only shows while its plugin really shares it.
public static class PopularPicks
{
    public sealed record Pick(string Label, string Plugin, string Function, string Compare = "on");

    public static readonly Pick[] All =
    [
        new("Artisan Is Busy", "Artisan", "Artisan.IsBusy"),
        new("Artisan Is Working Through a List", "Artisan", "Artisan.IsListRunning"),
        new("Artisan Endurance Is On", "Artisan", "Artisan.GetEnduranceStatus"),
        new("AutoDuty Has Stopped", "AutoDuty", "AutoDuty.IsStopped"),
        new("AutoRetainer Is Busy", "AutoRetainer", "AutoRetainer.PluginState.IsBusy"),
        new("Deliveroo Is Turning In", "Deliveroo", "Deliveroo.IsTurnInRunning"),
        new("Dropbox Is Trading", "Dropbox", "Dropbox.IsBusy"),
        new("GatherBuddy Auto-Gather Is On", "GatherBuddyReborn", "GatherBuddyReborn.IsAutoGatherEnabled"),
        new("Lifestream Is Travelling", "Lifestream", "Lifestream.IsBusy"),
        new("Penumbra Is Enabled", "Penumbra", "Penumbra.GetEnabledState"),
        new("Questionable Is Running", "Questionable", "Questionable.IsRunning"),
        new("TextAdvance Is Busy", "TextAdvance", "TextAdvance.IsBusy"),
        new("vnavmesh Is Moving You", "vnavmesh", "vnavmesh.Path.IsRunning"),
        new("vnavmesh Is Ready", "vnavmesh", "vnavmesh.Nav.IsReady"),
        new("YesAlready Is On", "YesAlready", "YesAlready.IsPluginEnabled"),
    ];

    // Every word of the search in the label. Shared says whether a function is there to ask right now.
    public static List<Pick> Find(string? search, Func<string, bool> shared)
    {
        var words = (search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. All.Where(p => words.All(w => p.Label.Contains(w, StringComparison.OrdinalIgnoreCase)) && shared(p.Function))];
    }

    public static void Use(Card card, Pick pick)
    {
        card.Value = pick.Function;
        card.Extra = string.Empty;
        card.Option = pick.Compare == "on" ? string.Empty : pick.Compare;
    }
}
