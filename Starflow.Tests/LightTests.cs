using System;
using System.Collections.Generic;
using Starflow;
using Xunit;

namespace Starflow.Tests;

// Starflow reads what something asks for, and nothing else.
public class LightTests
{
    private sealed class Part(string name, bool on, bool first = false)
    {
        internal string Name => name;
        internal bool IsEnabled => on;
        internal bool IsDefaultProfile => first;
    }

    private sealed class Manager
    {
        public IEnumerable<Part> Profiles => [new Part("Default", true, true), new Part("Duty", false), new Part("Chat", true)];
    }

    [Fact]
    public void Collections_come_from_what_is_on_now()
    {
        var live = PluginCollections.Live(new Manager());
        Assert.Equal([("Duty", false), ("Chat", true)], live);
        Assert.Null(PluginCollections.Live(null));
        Assert.Null(PluginCollections.Live(new object()));
    }

    [Fact]
    public void A_value_is_read_once_and_only_when_asked()
    {
        var reads = 0;
        var world = new World { PeopleSource = () => { reads++; return [new Person("Ann Ash", string.Empty, 1, default, 3) { OnMe = true }, new Person("Bo Birch", string.Empty, 2, default, 45)]; } };
        Assert.Equal(0, reads);
        Assert.Equal(1, world.Nearby);
        Assert.Equal(["Ann Ash"], world.Targeters);
        Assert.Equal(["Ann Ash"], world.NearbyNames);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void A_state_is_looked_up_once_and_only_when_asked()
    {
        var looks = new List<string>();
        var world = new World
        {
            Places = new(StringComparer.OrdinalIgnoreCase) { "Town" },
            StateReaders = new Dictionary<string, Func<World, bool>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Mounted"] = _ => { looks.Add("Mounted"); return true; },
                ["Typing"] = _ => { looks.Add("Typing"); return false; },
            },
        };
        Assert.True(world.Has("Town"));
        Assert.Empty(looks);
        Assert.True(world.Has("mounted") && world.Has("Mounted"));
        Assert.False(world.Has("Typing") || world.Has("Typing"));
        Assert.Equal(["Mounted", "Typing"], looks);
        Assert.Equal(["Mounted", "Town"], world.AllStates());
    }

    [Fact]
    public void Only_what_the_flows_need_is_followed()
    {
        static FlowItem Of(string type, bool off = false) => new() { Cards = [new Card { Section = Section.When, Type = type, Off = off }] };
        Assert.Equal(Tracks.None, Following.For([Of(CardType.Zone), Of(CardType.Hurt, true)]));
        Assert.Equal(Tracks.Hurt | Tracks.Friends, Following.For([Of(CardType.Hurt), Of(CardType.Friend)]));
        Assert.Equal(Tracks.Health, Following.For([Of(CardType.HealthChange)]));
    }

    [Fact]
    public void Starting_again_after_a_rest_is_not_an_arrival()
    {
        var m = new Moments();
        var at = DateTime.UtcNow;
        m.At("Me@Here", "Here", 1, "One", false, at);
        m.Rest();
        m.At("Me@Here", "Here", 2, "Two", false, at);
        Assert.Empty(m.Recent(at));
        m.At("Me@Here", "Here", 3, "Three", false, at);
        Assert.Single(m.Recent(at));
    }
}
