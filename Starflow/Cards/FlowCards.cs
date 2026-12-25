using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// Flows that look at other flows, and switch them. The engine does the switching.
internal static class FlowCards
{
    private const string Group = "Flows";

    public static readonly CardInfo[] All =
    [
        // Option is blank for running, or "ready" for switched on.
        CardInfo.When(CardType.FlowState, "Flow State", "Another flow is running or switched on", Group) with
        {
            Find = "folder chain enabled active",
            // What it reacts to could be anything, so the same limit on combat actions applies.
            Reactive = true,
            Match = (w, c, v) => ValueList.Parts(v) is { Count: > 0 } parts && (c.All ? parts.TrueForAll(p => Is(w, c, p)) : parts.Exists(p => Is(w, c, p))),
            Gap = c => ValueList.Parts(c.Value) is not { Count: > 0 } parts ? "flow to look at" : parts.Exists(FlowSwitch.Known) ? null : "flow that is still in your list",
            Chip = c => Listed("Flow", c, "State", FlowSwitch.Name) + (c.Option == "ready" ? " Switched On" : " Running"),
            Now = (w, c) => string.Join(", ", ValueList.Parts(c.Value).Take(4).Select(p => $"{FlowSwitch.Name(p)} is {(w.FlowState?.Invoke(p) is not { } s ? "gone" : s.Running ? "running" : s.On ? "switched on" : "switched off")}")),
            Yours = Pointed,
        },
        CardInfo.Do(CardType.FlowSet, "Switch a Flow", "Turn a flow or a whole folder on or off", Group) with
        {
            OnceToo = _ => true,
            NoCharacter = _ => true,
            Find = "enable disable folder raid night chain",
            Gap = c => Blank(c.Value) ? "flow or folder" : FlowSwitch.Known(c.Value) ? null : "flow that is still in your list",
            Chip = c => $"Turn {(c.Flag ? "On" : "Off")} {FlowSwitch.Name(c.Value)}",
            Slotted = c => FlowSwitch.Slot(c) is not null,
            Yours = Pointed,
        },
    ];

    private static bool Is(World world, Card card, string part) => world.FlowState?.Invoke(part) is { } state && (card.Option == "ready" ? state.On : state.Running);

    // The next player has other flows.
    private static string? Pointed(Card card) => FlowSwitch.Targets(card).Any() ? "flow" : null;
}
