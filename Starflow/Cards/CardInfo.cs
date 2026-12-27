using System;

namespace Starflow;

// The text a card holds that someone typed. Publish leaves it out unless it is plain or ticked.
[Flags]
public enum TypedText
{
    None = 0,
    // Value is free text.
    Value = 1,
    // Option, or the lines of Extra, take a setting. A number, on or off, or one plain word can go out as it is.
    Option = 2,
    Extra = 4,
    // Extra holds player names to look for.
    Names = 8,
}

// One card type: what it is called, how it starts, what it still needs, what it says, and when it matches.
// The rows live in this folder, one file per heading of the + Add list. To add a card, add its type in Core/Models.cs
// and its row here, then its editor in Windows. A Do card also needs its line in Core/Actions.cs.
// No Dalamud types, so it can be tested.
public sealed record CardInfo(string Type, string Label, string Hint, string Group, bool Condition)
{
    // More words the + Add search finds this card by. Not shown, so the line under the name stays short.
    public string Find { get; init; } = string.Empty;
    // When and Until: true now. Value comes trimmed.
    public Func<World, Card, string, bool>? Match { get; init; }
    // Fills in a new card.
    public Action<Card>? Start { get; init; }
    // What a card still needs before its flow can run, or null.
    public Func<Card, string?>? Gap { get; init; }
    // The words on the card.
    public Func<Card, string>? Chip { get; init; }
    // What the game says right now, for the details panel.
    public Func<World, Card, string>? Now { get; init; }
    // When: the player it is about while it is true, as Name@World or the name alone. For {who}.
    public Func<World, Card, string?>? About { get; init; }
    // When: what was said while it is true, piece by piece. For {event}.
    public Func<World, Card, string[]?>? Said { get; init; }
    // The other plugin this card works through.
    public Func<Card, string?>? Needs { get; init; }
    // Whether the card, as filled in, has something to put back.
    public Func<Card, bool>? Slotted { get; init; }
    // Do: a tick on the card says whether it goes back.
    public Func<Card, bool>? CanGoBack { get; init; }
    // Do: Run Once runs it too, though nothing puts it back then.
    public Func<Card, bool>? OnceToo { get; init; }
    // Do: whether the card, as filled in, can hold several values and use one at random.
    public Func<Card, bool>? Random { get; init; }
    // Changes something that Revert can't undo, when it isn't slotted.
    public bool Lasts { get; init; }
    // Reads moment-to-moment play or other people. Its flow can't send combat actions.
    public bool Reactive { get; init; }
    // Do: works with no character in, at the title screen or character select. Nothing here means it needs one.
    public Func<Card, bool>? NoCharacter { get; init; }
    // Works with a blank value.
    public bool BlankOk { get; init; }
    // Kept for older flows, not offered in the + Add list.
    public bool Unlisted { get; init; }
    // Publish: what the next player has to pick for themselves, or null when the card can go out as it is.
    public Func<Card, string?>? Yours { get; init; }
    public TypedText Typed { get; init; }

    public static CardInfo When(string type, string label, string hint, string group) => new(type, label, hint, group, true);

    public static CardInfo Do(string type, string label, string hint, string group) => new(type, label, hint, group, false);
}
