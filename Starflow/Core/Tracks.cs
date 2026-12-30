using System;
using System.Collections.Generic;

namespace Starflow;

// What only shows as a change from one check to the next, so it has to be looked at every time to be noticed.
[Flags]
public enum Tracks
{
    None = 0,
    // Hits you take.
    Hurt = 1,
    // Who goes down, gets back up, or takes a big hit.
    Health = 2,
    // Friends coming and going, from the friend list. The game's own message works without this.
    Friends = 4,
    // Moodles going on and coming off, when Moodles says so.
    Moodles = 8,
    // Messages the game shows on screen.
    Screen = 16,
    // Which plugin windows are open.
    Windows = 32,
    // Your look, when Glamourer says it is done changing.
    Looks = 64,
    // Pair requests in sync plugins.
    Sync = 128,
    // What goes into your bags.
    Items = 256,
    // Abilities and spells as they take effect.
    Abilities = 512,
    All = Hurt | Health | Friends | Moodles | Screen | Windows | Looks | Sync | Items | Abilities,
}

// Which of those the given flows need. No Dalamud types, so it can be tested.
public static class Following
{
    public static Tracks For(IEnumerable<FlowItem> flows)
    {
        var need = Tracks.None;
        foreach (var flow in flows)
            foreach (var card in flow.Cards)
                if (!card.Off) need |= For(card.Type);
        return need;
    }

    private static Tracks For(string type) => type switch
    {
        CardType.Hurt => Tracks.Hurt,
        CardType.HealthChange => Tracks.Health,
        CardType.Friend => Tracks.Friends,
        CardType.MoodleMoment => Tracks.Moodles,
        CardType.OnScreen => Tracks.Screen,
        CardType.PluginWindow => Tracks.Windows,
        CardType.LookChange => Tracks.Looks,
        CardType.PairAsk => Tracks.Sync,
        CardType.GotItem => Tracks.Items,
        CardType.Ability => Tracks.Abilities,
        _ => Tracks.None,
    };
}
