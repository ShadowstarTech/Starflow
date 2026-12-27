using System;
using System.Linq;

namespace Starflow;

// What Starflow does while no character is in: at the title screen, character select, and character creation.
// No Dalamud types, so it can be tested.
public static class LoggedOut
{
    // The states that are only true there. The first covers all of them.
    public static readonly string[] States = ["LoggedOut", "TitleScreen", "CharacterSelect", "CharacterCreation"];

    // A flow runs there only when one of its When cards asks for it. "Not in combat" is true at the title screen too,
    // and a flow that says so is not meant for it.
    public static bool Waits(FlowItem flow) => flow.Active(Section.When).Exists(c =>
        c.Type == CardType.State && Eval.Words(c.Value).Any(v => Asks(v, c.Not)));

    public static bool Asks(string value, bool not) =>
        StateTable.Find(value) is { } state && (not ? state.Key == "LoggedIn" : States.Contains(state.Key));

    // Whether a Do card works without a character. Commands, status, and looks need one.
    public static bool Runs(Card card) => card.Type is CardType.Wait or CardType.WaitUntil || CardTable.Find(card.Type)?.NoCharacter?.Invoke(card) == true;
}
